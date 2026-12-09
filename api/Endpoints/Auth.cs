using System.ComponentModel.DataAnnotations;
using System.Text;
using Foundit.Api.Data;
using Foundit.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Foundit.Api.Endpoints;

public static class AuthEndpoints
{
    public static void Map(WebApplication app)
    {
        // Creates a local user account and returns a signed access token.
        app.MapPost("/api/auth/register", async (RegisterRequest request, AppDb db, JwtTokens tokens, CancellationToken ct) =>
        {
            var name = request.FullName?.Trim() ?? "";
            var email = request.Email?.Trim().ToLowerInvariant() ?? "";
            if (name.Length is < 2 or > 150 || !new EmailAddressAttribute().IsValid(email))
                return Results.BadRequest(new { error = "Enter a valid name and email address." });
            if (request.Password is null || request.Password.Length < 8 || Encoding.UTF8.GetByteCount(request.Password) > 72)
                return Results.BadRequest(new { error = "Password must be at least 8 characters and at most 72 bytes." });
            if (await db.Users.AnyAsync(user => user.Email == email, ct))
                return Results.Conflict(new { error = "An account with this email already exists." });

            var user = new User
            {
                FullName = name,
                Email = email,
                Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim(),
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
                AccountStatus = "active"
            };
            db.Users.Add(user);
            try { await db.SaveChangesAsync(ct); }
            catch (DbUpdateException) { return Results.Conflict(new { error = "An account with this email already exists." }); }
            return Results.Ok(new { token = tokens.Create(user), user = new UserSummary(user.Id, user.FullName, user.Email, user.Phone, user.AccountStatus, user.CreatedAt) });
        }).AllowAnonymous();

        // Verifies a password and issues a new JWT for an active account.
        app.MapPost("/api/auth/login", async (LoginRequest request, AppDb db, JwtTokens tokens, CancellationToken ct) =>
        {
            var email = request.Email?.Trim().ToLowerInvariant() ?? "";
            var user = await db.Users.FirstOrDefaultAsync(entry => entry.Email == email, ct);
            if (user is null || user.AccountStatus != "active" || !BCrypt.Net.BCrypt.Verify(request.Password ?? "", user.PasswordHash))
                return Results.Unauthorized();
            return Results.Ok(new { token = tokens.Create(user), user = new UserSummary(user.Id, user.FullName, user.Email, user.Phone, user.AccountStatus, user.CreatedAt) });
        }).AllowAnonymous();

        app.MapPost("/api/auth/avatar", async (System.Security.Claims.ClaimsPrincipal principal, HttpRequest request, AppDb db, CancellationToken ct) =>
        {
            if (!request.HasFormContentType) return Results.BadRequest(new { error = "Choose a photo." });
            var file = (await request.ReadFormAsync(ct)).Files.GetFile("image");
            if (file is null) return Results.BadRequest(new { error = "Choose a photo." });
            UploadedImage image;
            try { image = await UploadValidation.ReadAsync(file, ct); }
            catch (InvalidDataException ex) { return Results.BadRequest(new { error = ex.Message }); }
            var pref = await Preferences(db, CurrentUser.Id(principal), ct);
            pref.Avatar = image.Bytes;
            pref.AvatarType = image.MimeType;
            pref.AvatarKey = Guid.NewGuid().ToString("N");
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { pref.AvatarUrl });
        }).RequireAuthorization();
        app.MapGet("/api/auth/avatar/{id:long}/{key}", async (ulong id, string key, AppDb db, CancellationToken ct) =>
        {
            var photo = await db.Preferences.AsNoTracking().Where(x => x.UserId == id && x.AvatarKey == key)
                .Select(x => new { x.Avatar, x.AvatarType }).FirstOrDefaultAsync(ct);
            return photo?.Avatar is null ? Results.NotFound() : Results.Bytes(photo.Avatar, photo.AvatarType);
        });

        // Returns the signed-in user's profile.
        app.MapGet("/api/auth/me", async (System.Security.Claims.ClaimsPrincipal principal, AppDb db, CancellationToken ct) =>
        {
            var id = CurrentUser.Id(principal);
            var user = await db.Users.AsNoTracking().FirstOrDefaultAsync(entry => entry.Id == id, ct);
            return user is null ? Results.NotFound() : Results.Ok(Profile(user, await Preferences(db, id, ct), principal.HasClaim("admin","true")));
        }).RequireAuthorization();

        // Updates profile fields and changes the password only after checking the current password.
        app.MapPut("/api/auth/me", async (
            ProfileUpdateRequest request,
            System.Security.Claims.ClaimsPrincipal principal,
            AppDb db,
            CancellationToken ct) =>
        {
            var id = CurrentUser.Id(principal);
            var user = await db.Users.FirstOrDefaultAsync(entry => entry.Id == id, ct);
            if (user is null) return Results.NotFound();
            var name = request.FullName?.Trim() ?? user.FullName;
            if (name.Length is < 2 or > 150) return Results.BadRequest(new { error = "Name must be between 2 and 150 characters." });
            if (!string.IsNullOrEmpty(request.NewPassword))
            {
                if (request.NewPassword.Length < 8 || Encoding.UTF8.GetByteCount(request.NewPassword) > 72)
                    return Results.BadRequest(new { error = "New password must be at least 8 characters and at most 72 bytes." });
                if (string.IsNullOrEmpty(request.CurrentPassword) || !BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
                    return Results.BadRequest(new { error = "Current password is incorrect." });
                user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            }
            var pref = await Preferences(db, id, ct);
            if (request.Language is not (null or "ar" or "en")) return Results.BadRequest(new { error = "Unsupported language." });
            pref.Language = request.Language ?? pref.Language;
            pref.NotifyMatches = request.NotifyMatches ?? pref.NotifyMatches;
            pref.NotifyUpdates = request.NotifyUpdates ?? pref.NotifyUpdates;
            pref.AllowLocation = request.AllowLocation ?? pref.AllowLocation;
            user.FullName = name;
            if (request.Phone != null) user.Phone = string.IsNullOrWhiteSpace(request.Phone) ? null : request.Phone.Trim();
            await db.SaveChangesAsync(ct);
            return Results.Ok(Profile(user, pref, principal.HasClaim("admin","true")));
        }).RequireAuthorization();
    }
    private static async Task<UserPreferences> Preferences(AppDb db, ulong id, CancellationToken ct)
    {
        await db.Database.ExecuteSqlInterpolatedAsync($"INSERT IGNORE INTO user_preferences (user_id) VALUES ({id})", ct);
        return await db.Preferences.SingleAsync(p => p.UserId == id, ct);
    }

    private static object Profile(User user, UserPreferences preferences, bool isAdmin) => new {
        user.Id, user.FullName, user.Email, user.Phone, user.AccountStatus, user.CreatedAt, isAdmin,
        preferences.AvatarUrl, preferences.Language, preferences.NotifyMatches, preferences.NotifyUpdates, preferences.AllowLocation
    };
}

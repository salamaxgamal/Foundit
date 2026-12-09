using System.Security.Claims;
using Foundit.Api.Data;
using Foundit.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Foundit.Api.Endpoints;

public static class MatchesEndpoints
{
    public static void Map(WebApplication app)
    {
        // Lists the signed-in user's suggested, contacted, and confirmed matches.
        app.MapGet("/api/matches/mine", async (ClaimsPrincipal principal, AppDb db, CancellationToken ct) =>
        {
            var userId = CurrentUser.Id(principal);
            var matches = await MatchQuery(db)
                .Where(match => match.LostReport.UserId == userId || match.FoundReport.UserId == userId)
                .OrderByDescending(match => match.SimilarityScore).ThenByDescending(match => match.CreatedAt).ToListAsync(ct);
            return Results.Ok(matches.Select(MatchSummary.From));
        }).RequireAuthorization();

        // Returns one match only to its lost and found report owners.
        app.MapGet("/api/matches/{id:long}", async (
            ulong id, ClaimsPrincipal principal, AppDb db, CancellationToken ct) =>
        {
            var userId = CurrentUser.Id(principal);
            var match = await MatchQuery(db).FirstOrDefaultAsync(entry => entry.Id == id
                && (entry.LostReport.UserId == userId || entry.FoundReport.UserId == userId), ct);
            return match is null ? Results.NotFound() : Results.Ok(MatchSummary.From(match));
        }).RequireAuthorization();

        // Connects one of the user's lost reports to a found report and opens its message thread.
        app.MapPost("/api/matches/claim", async (
            ClaimRequest request, ClaimsPrincipal principal, AppDb db, CancellationToken ct) =>
        {
            var userId = CurrentUser.Id(principal);
            if (request.LostReportId == request.FoundReportId) return Results.BadRequest(new { error = "Choose two different reports." });
            var lost = await db.Reports.FirstOrDefaultAsync(report => report.Id == request.LostReportId
                && report.UserId == userId && report.ReportType == "lost" && (report.Status == "active" || report.Status == "matched"), ct);
            var found = await db.Reports.FirstOrDefaultAsync(report => report.Id == request.FoundReportId
                && report.ReportType == "found" && (report.Status == "active" || report.Status == "matched"), ct);
            if (lost is null || found is null || found.UserId == userId) return Results.NotFound(new { error = "Choose one of your active lost reports and an active found report." });

            var match = await db.Matches.FirstOrDefaultAsync(entry => entry.LostReportId == lost.Id && entry.FoundReportId == found.Id, ct);
            if (match is null)
            {
                match = new ItemMatch
                {
                    LostReportId = lost.Id,
                    FoundReportId = found.Id,
                    SimilarityScore = 0,
                    MatchStatus = "contacted"
                };
                db.Matches.Add(match);
            }
            else if (match.MatchStatus == "suggested")
                match.MatchStatus = "contacted";
            else if (match.MatchStatus is "rejected" or "confirmed")
                return Results.Conflict(new { error = "This match can no longer be claimed." });

            lost.Status = "matched";
            found.Status = "matched";
            if (!await db.Preferences.AnyAsync(p => p.UserId == found.UserId && !p.NotifyUpdates, ct))
                db.Notifications.Add(new Notification
            {
                UserId = found.UserId,
                Match = match,
                NotificationType = "status_update",
                Title = "Someone is asking about your found item",
                Body = $"A user says your {found.ItemName} may be their {lost.ItemName}."
            });
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { matchId = match.Id, matchStatus = match.MatchStatus, messageThread = $"/api/matches/{match.Id}/messages" });
        }).RequireAuthorization();

        // Confirms the handover for the found-item owner and removes both reports' photos.
        app.MapPost("/api/matches/{id:long}/confirm", async (
            ulong id, ClaimsPrincipal principal, AppDb db, ImageCleanup cleanup, CancellationToken ct) =>
        {
            var userId = CurrentUser.Id(principal);
            var match = await db.Matches.Include(entry => entry.LostReport).Include(entry => entry.FoundReport)
                .FirstOrDefaultAsync(entry => entry.Id == id, ct);
            if (match is null) return Results.NotFound();
            if (match.FoundReport.UserId != userId && !principal.HasClaim("admin", "true")) return Results.Forbid();
            if (match.MatchStatus is "rejected") return Results.Conflict(new { error = "A rejected match cannot be confirmed." });
            var firstConfirmation = match.MatchStatus != "confirmed";
            match.MatchStatus = "confirmed";
            match.LostReport.Status = "returned";
            match.FoundReport.Status = "returned";
            if (firstConfirmation && !await db.Preferences.AnyAsync(p => p.UserId == match.LostReport.UserId && !p.NotifyUpdates, ct))
            {
                db.Notifications.Add(new Notification
                {
                    UserId = match.LostReport.UserId,
                    Match = match,
                    NotificationType = "status_update",
                    Title = "Your item was returned",
                    Body = $"The owner of {match.FoundReport.ItemName} confirmed the handover."
                });
            }
            await db.SaveChangesAsync(ct);
            await cleanup.CleanupReportsAsync(db, [match.LostReportId, match.FoundReportId], ct);
            return Results.Ok(new { status = "confirmed", photosRemoved = true });
        }).RequireAuthorization();

        // Allows the found-item owner to reject a claim without creating another table.
        app.MapPost("/api/matches/{id:long}/reject", async (
            ulong id, ClaimsPrincipal principal, AppDb db, CancellationToken ct) =>
        {
            var userId = CurrentUser.Id(principal);
            var match = await db.Matches.Include(entry => entry.FoundReport).FirstOrDefaultAsync(entry => entry.Id == id, ct);
            if (match is null) return Results.NotFound();
            if (match.FoundReport.UserId != userId && !principal.HasClaim("admin", "true")) return Results.Forbid();
            if (match.MatchStatus == "confirmed") return Results.Conflict(new { error = "A confirmed match cannot be rejected." });
            match.MatchStatus = "rejected";
            await db.SaveChangesAsync(ct);
            return Results.Ok(new { status = match.MatchStatus });
        }).RequireAuthorization();
    }

    private static IQueryable<ItemMatch> MatchQuery(AppDb db) => db.Matches.AsNoTracking()
        .Include(match => match.LostReport).ThenInclude(report => report.User)
        .Include(match => match.LostReport).ThenInclude(report => report.Category)
        .Include(match => match.LostReport).ThenInclude(report => report.Images)
        .Include(match => match.FoundReport).ThenInclude(report => report.User)
        .Include(match => match.FoundReport).ThenInclude(report => report.Category)
        .Include(match => match.FoundReport).ThenInclude(report => report.Images);
}

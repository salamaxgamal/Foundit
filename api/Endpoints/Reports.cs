using System.Security.Claims;
using Foundit.Api.Data;
using Foundit.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Foundit.Api.Endpoints;

public static class ReportsEndpoints
{
    public static void Map(WebApplication app)
    {
        // Lists the categories kept in the supplied database schema.
        app.MapGet("/api/categories", async (AppDb db, CancellationToken ct) =>
            Results.Ok(await db.Categories.AsNoTracking().OrderBy(category => category.Name)
                .Select(category => new CategorySummary(category.Id, category.Name)).ToListAsync(ct)))
            .AllowAnonymous();

        // Returns public, database-backed counts for the landing page.
        app.MapGet("/api/stats/public", async (AppDb db, CancellationToken ct) =>
        {
            var reports = db.Reports.AsNoTracking().Where(report => report.Status != "closed");
            return Results.Ok(new
            {
                totalReports = await reports.CountAsync(ct),
                lostReports = await reports.CountAsync(report => report.ReportType == "lost", ct),
                foundReports = await reports.CountAsync(report => report.ReportType == "found", ct),
                reunitedItems = await db.Reports.CountAsync(report => report.Status == "returned", ct)
            });
        }).AllowAnonymous();

        // Searches public reports by text, type, category, and creation date.
        app.MapGet("/api/reports", async (
            AppDb db, string? type, string? q, string? category, string? sort, int? skip, int? take, CancellationToken ct) =>
        {
            var query = db.Reports.AsNoTracking()
                .Include(report => report.User).Include(report => report.Category).Include(report => report.Images)
                .Where(report => report.Status != "closed");
            var reportType = (type ?? "all").Trim().ToLowerInvariant();
            if (reportType is "lost" or "found") query = query.Where(report => report.ReportType == reportType);
            if (!string.IsNullOrWhiteSpace(q))
            {
                var term = $"%{q.Trim()}%";
                query = query.Where(report => EF.Functions.Like(report.ItemName, term)
                    || (report.Description != null && EF.Functions.Like(report.Description, term))
                    || EF.Functions.Like(report.LocationText, term));
            }
            if (!string.IsNullOrWhiteSpace(category) && !string.Equals(category, "all", StringComparison.OrdinalIgnoreCase))
                query = query.Where(report => report.Category != null && report.Category.Name == category);
            query = string.Equals(sort, "oldest", StringComparison.OrdinalIgnoreCase)
                ? query.OrderBy(report => report.CreatedAt).ThenBy(report => report.Id)
                : query.OrderByDescending(report => report.CreatedAt).ThenByDescending(report => report.Id);
            var results = await query.Skip(Math.Max(skip ?? 0, 0)).Take(Math.Clamp(take ?? 24, 1, 60)).ToListAsync(ct);
            return Results.Ok(results.Select(ReportSummary.From));
        }).AllowAnonymous();

        // Returns the signed-in user's reports for dashboards and claim selection.
        app.MapGet("/api/reports/mine", async (ClaimsPrincipal principal, AppDb db, string? type, CancellationToken ct) =>
        {
            var id = CurrentUser.Id(principal);
            var query = db.Reports.AsNoTracking()
                .Include(report => report.User).Include(report => report.Category).Include(report => report.Images)
                .Where(report => report.UserId == id);
            if (type is "lost" or "found") query = query.Where(report => report.ReportType == type);
            var results = await query.OrderByDescending(report => report.CreatedAt).ToListAsync(ct);
            return Results.Ok(results.Select(ReportSummary.From));
        }).RequireAuthorization();

        // Returns one report with owner, category, and uploaded image metadata.
        app.MapGet("/api/reports/{id:long}", async (ulong id, AppDb db, CancellationToken ct) =>
        {
            var report = await ReportQuery(db).FirstOrDefaultAsync(entry => entry.Id == id && entry.Status != "closed", ct);
            return report is null ? Results.NotFound() : Results.Ok(ReportSummary.From(report));
        }).AllowAnonymous();

        // Streams a stored user upload without introducing bundled or placeholder photos.
        app.MapGet("/api/reports/{id:long}/images/{imageId:long}", async (
            ulong id, ulong imageId, AppDb db, IConfiguration config, CancellationToken ct) =>
        {
            var row = await db.ReportImages.AsNoTracking()
                .FirstOrDefaultAsync(image => image.Id == imageId && image.ReportId == id, ct);
            if (row is null) return Results.NotFound();
            var path = Path.Combine(config["Storage:UploadsPath"] ?? "/app/uploads", Path.GetFileName(row.StoragePath));
            return File.Exists(path) ? Results.File(path, row.MimeType) : Results.NotFound();
        }).AllowAnonymous();

        // Creates a lost or found report from the authenticated user's details.
        app.MapPost("/api/reports", async (
            ReportCreateRequest request, ClaimsPrincipal principal, AppDb db, CancellationToken ct) =>
        {
            var reportType = request.ReportType?.Trim().ToLowerInvariant();
            var itemName = request.ItemName?.Trim() ?? "";
            var location = request.LocationText?.Trim() ?? "";
            if (reportType is not ("lost" or "found") || itemName.Length is < 2 or > 150
                || location.Length > 255 || request.EventDate == default)
                return Results.BadRequest(new { error = "Complete the item name, type and date." });
            if ((request.Description?.Trim().Length ?? 0) is < 10 or > 4000)
                return Results.BadRequest(new { error = "Describe the item in 10 to 4000 characters." });
            if ((request.Latitude.HasValue != request.Longitude.HasValue) || request.Latitude is < -90 or > 90 || request.Longitude is < -180 or > 180)
                return Results.BadRequest(new { error = "Invalid coordinates." });
            if (request.CategoryId.HasValue && !await db.Categories.AnyAsync(category => category.Id == request.CategoryId, ct))
                return Results.BadRequest(new { error = "Choose a valid category." });
            var report = new Report
            {
                UserId = CurrentUser.Id(principal),
                CategoryId = request.CategoryId,
                ReportType = reportType,
                ItemName = itemName,
                Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
                LocationText = location,
                Latitude = request.Latitude,
                Longitude = request.Longitude,
                EventDate = request.EventDate,
                Status = "active"
            };
            await using var transaction = await db.Database.BeginTransactionAsync(ct);
            db.Reports.Add(report);
            await db.SaveChangesAsync(ct);
            await MatchWorker.Enqueue(db, report.Id, ct);
            await transaction.CommitAsync(ct);
            await db.Entry(report).Reference(entry => entry.User).LoadAsync(ct);
            if (report.CategoryId.HasValue) await db.Entry(report).Reference(entry => entry.Category).LoadAsync(ct);
            return Results.Created($"/api/reports/{report.Id}", ReportSummary.From(report));
        }).RequireAuthorization();

        // Saves validated user images, indexes found reports, and suggests visual matches for lost reports.
        app.MapPost("/api/reports/{id:long}/images", async (
            ulong id, ClaimsPrincipal principal, HttpRequest request, AppDb db, AiClient ai,
            IConfiguration config, ILoggerFactory loggerFactory, CancellationToken ct) =>
        {
            var report = await db.Reports.Include(entry => entry.Images)
                .FirstOrDefaultAsync(entry => entry.Id == id, ct);
            if (report is null) return Results.NotFound();
            var admin = principal.HasClaim("admin", "true");
            if (report.UserId != CurrentUser.Id(principal) && !admin) return Results.Forbid();
            if (!request.HasFormContentType) return Results.BadRequest(new { error = "Send the photo fields as multipart form data." });
            var form = await request.ReadFormAsync(ct);
            var files = form.Files.GetFiles("images");
            if (files.Count == 0) return Results.BadRequest(new { error = "Choose at least one image." });
            if (files.Count > 8 || report.Images.Count + files.Count > 8)
                return Results.BadRequest(new { error = "A report can have at most 8 images." });

            var uploadRoot = config["Storage:UploadsPath"] ?? "/app/uploads";
            Directory.CreateDirectory(uploadRoot);
            var saved = new List<(UploadedImage Image, string Name)>();
            try
            {
                foreach (var file in files)
                {
                    var image = await UploadValidation.ReadAsync(file, ct);
                    var name = $"{Guid.NewGuid():N}{image.Extension}";
                    await File.WriteAllBytesAsync(Path.Combine(uploadRoot, name), image.Bytes, ct);
                    saved.Add((image, name));
                    db.ReportImages.Add(new ReportImage
                    {
                        ReportId = id,
                        StoragePath = name,
                        OriginalFileName = image.OriginalName.Length > 255 ? image.OriginalName[..255] : image.OriginalName,
                        MimeType = image.MimeType,
                        FileSizeBytes = (ulong)image.Bytes.Length,
                        IsPrimary = report.Images.Count == 0 && saved.Count == 1
                    });
                }
                await using var transaction = await db.Database.BeginTransactionAsync(ct);
                await db.SaveChangesAsync(ct);
                await MatchWorker.Enqueue(db, id, ct);
                await transaction.CommitAsync(ct);
            }
            catch (InvalidDataException ex)
            {
                foreach (var entry in saved) { var path = Path.Combine(uploadRoot, entry.Name); if (File.Exists(path)) File.Delete(path); }
                return Results.BadRequest(new { error = ex.Message });
            }
            catch
            {
                foreach (var entry in saved) { var path = Path.Combine(uploadRoot, entry.Name); if (File.Exists(path)) File.Delete(path); }
                throw;
            }

            var imageRows = await db.ReportImages.Where(image => image.ReportId == id).ToListAsync(ct);
            if (report.ReportType == "found")
            {
                var aiFiles = imageRows.Select(image => new AiFile(
                    Path.Combine(uploadRoot, Path.GetFileName(image.StoragePath)), image.StoragePath)).ToList();
                try { await ai.AddItemAsync(id, aiFiles, ct); }
                catch (Exception ex)
                {
                    loggerFactory.CreateLogger("ReportImages").LogError(ex, "Found report {ReportId} was saved but could not be indexed.", id);
                    return Results.Problem("The photo was saved, but visual matching is not ready yet. Retry after the AI service is ready.", statusCode: 503);
                }
            }
            var result = await ReportQuery(db).FirstAsync(entry => entry.Id == id, ct);
            return Results.Ok(ReportSummary.From(result));
        }).RequireAuthorization();

        // Lets an owner close a report and invokes the combined disk, row, and FAISS cleanup.
        app.MapPatch("/api/reports/{id:long}/status", async (
            ulong id, ReportStatusRequest request, ClaimsPrincipal principal, AppDb db, ImageCleanup cleanup, CancellationToken ct) =>
        {
            if (request.Status != "closed") return Results.BadRequest(new { error = "Only closing a report is supported here." });
            var report = await db.Reports.FirstOrDefaultAsync(entry => entry.Id == id, ct);
            if (report is null) return Results.NotFound();
            if (report.UserId != CurrentUser.Id(principal) && !principal.HasClaim("admin", "true")) return Results.Forbid();
            report.Status = "closed";
            await db.SaveChangesAsync(ct);
            await cleanup.CleanupReportsAsync(db, [id], ct);
            return Results.NoContent();
        }).RequireAuthorization();

        // Deletes a report after removing its user images and FAISS vectors.
        app.MapDelete("/api/reports/{id:long}", async (
            ulong id, ClaimsPrincipal principal, AppDb db, ImageCleanup cleanup, CancellationToken ct) =>
        {
            var report = await db.Reports.FirstOrDefaultAsync(entry => entry.Id == id, ct);
            if (report is null) return Results.NotFound();
            if (report.UserId != CurrentUser.Id(principal) && !principal.HasClaim("admin", "true")) return Results.Forbid();
            await cleanup.CleanupReportsAsync(db, [id], ct);
            db.Reports.Remove(report);
            await db.SaveChangesAsync(ct);
            return Results.NoContent();
        }).RequireAuthorization();

        // Builds real personal dashboard totals and recent report and match activity.
        app.MapGet("/api/dashboard", async (ClaimsPrincipal principal, AppDb db, CancellationToken ct) =>
        {
            var userId = CurrentUser.Id(principal);
            var reports = await db.Reports.AsNoTracking()
                .Include(report => report.User).Include(report => report.Category).Include(report => report.Images)
                .Where(report => report.UserId == userId).OrderByDescending(report => report.CreatedAt).ToListAsync(ct);
            var memberMatches = db.Matches.AsNoTracking()
                .Where(match => match.LostReport.UserId == userId || match.FoundReport.UserId == userId);
            var matches = await memberMatches
                .Include(match => match.LostReport).ThenInclude(report => report.User)
                .Include(match => match.LostReport).ThenInclude(report => report.Category)
                .Include(match => match.LostReport).ThenInclude(report => report.Images)
                .Include(match => match.FoundReport).ThenInclude(report => report.User)
                .Include(match => match.FoundReport).ThenInclude(report => report.Category)
                .Include(match => match.FoundReport).ThenInclude(report => report.Images)
                .OrderByDescending(match => match.CreatedAt).ThenByDescending(match => match.Id).Take(5).ToListAsync(ct);
            var notifications = await db.Notifications.AsNoTracking().Where(notification => notification.UserId == userId)
                .OrderByDescending(notification => notification.CreatedAt).Take(5)
                .Select(notification => new NotificationSummary(notification.Id, notification.MatchId, notification.NotificationType,
                    notification.Title, notification.Body, notification.ReadAt, notification.CreatedAt)).ToListAsync(ct);
            return Results.Ok(new
            {
                stats = new
                {
                    myReports = reports.Count,
                    openReports = reports.Count(report => report.Status is "active" or "matched"),
                    potentialMatches = await memberMatches.CountAsync(match => match.MatchStatus == "suggested" || match.MatchStatus == "contacted", ct),
                    reunited = await memberMatches.CountAsync(match => match.MatchStatus == "confirmed", ct)
                },
                recentReports = reports.Take(5).Select(ReportSummary.From),
                recentMatches = matches.Select(MatchSummary.From),
                notifications
            });
        }).RequireAuthorization();

        // Searches found-report vectors with a user-supplied image and returns matching found reports.
        app.MapPost("/api/search/image", async (
            HttpRequest request, AppDb db, AiClient ai, CancellationToken ct) =>
        {
            if (!request.HasFormContentType) return Results.BadRequest(new { error = "Send an image as multipart form data." });
            var form = await request.ReadFormAsync(ct);
            var file = form.Files.GetFile("image");
            if (file is null) return Results.BadRequest(new { error = "Choose an image to search with." });
            UploadedImage image;
            try { image = await UploadValidation.ReadAsync(file, ct); }
            catch (InvalidDataException ex) { return Results.BadRequest(new { error = ex.Message }); }
            var take = int.TryParse(form["top_k"], out var requested) ? Math.Clamp(requested, 1, 30) : 10;
            IReadOnlyList<AiSearchResult> results;
            try { results = await ai.SearchAsync(image.Bytes, $"query{image.Extension}", take, 0, ct); }
            catch (Exception) { return Results.Problem("Visual search is not ready. Try again after the AI service starts.", statusCode: 503); }
            var reportIds = results.Select(result => ulong.TryParse(result.ItemId, out var id) ? id : 0).Where(id => id != 0).ToArray();
            var reports = await ReportQuery(db).Where(report => reportIds.Contains(report.Id)
                && report.ReportType == "found" && (report.Status == "active" || report.Status == "matched")).ToListAsync(ct);
            var byId = reports.ToDictionary(report => report.Id);
            var ordered = results.Where(result => ulong.TryParse(result.ItemId, out var id) && byId.ContainsKey(id))
                .Select(result => new { report = ReportSummary.From(byId[ulong.Parse(result.ItemId)]), similarityPercent = result.Percent });
            return Results.Ok(ordered);
        }).AllowAnonymous();
    }

    private static IQueryable<Report> ReportQuery(AppDb db) => db.Reports.AsNoTracking()
        .Include(report => report.User).Include(report => report.Category).Include(report => report.Images);
}

public static class CurrentUser
{
    public static ulong Id(ClaimsPrincipal principal)
    {
        var raw = principal.FindFirstValue(ClaimTypes.NameIdentifier);
        return ulong.TryParse(raw, out var id) ? id : throw new UnauthorizedAccessException("The token does not contain a valid user id.");
    }
}

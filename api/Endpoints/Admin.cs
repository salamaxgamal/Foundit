using Foundit.Api.Data;
using Foundit.Api.Services;
using Microsoft.EntityFrameworkCore;

namespace Foundit.Api.Endpoints;

public static class AdminEndpoints
{
    public static void Map(WebApplication app)
    {
        var group = app.MapGroup("/api/admin").RequireAuthorization(policy => policy.RequireClaim("admin", "true"));

        // Returns database-backed activity totals and 30-day lost/found chart points.
        group.MapGet("/stats", async (AppDb db, CancellationToken ct) =>
        {
            var reports = db.Reports.AsNoTracking();
            var today = DateTime.UtcNow.Date;
            var from = today.AddDays(-29);
            var recent = await reports.Where(report => report.CreatedAt >= from)
                .Select(report => new { report.ReportType, report.CreatedAt }).ToListAsync(ct);
            var points = Enumerable.Range(0, 30).Select(offset =>
            {
                var date = from.AddDays(offset);
                return new
                {
                    date = date.ToString("yyyy-MM-dd"),
                    lost = recent.Count(report => report.ReportType == "lost" && report.CreatedAt.Date == date),
                    found = recent.Count(report => report.ReportType == "found" && report.CreatedAt.Date == date)
                };
            }).ToArray();
            return Results.Ok(new
            {
                totalReports = await reports.CountAsync(ct),
                resolved = await db.Matches.CountAsync(match => match.MatchStatus == "confirmed", ct),
                pending = await db.Matches.CountAsync(match => match.MatchStatus == "suggested" || match.MatchStatus == "contacted", ct),
                activeUsers = await db.Users.CountAsync(user => user.AccountStatus == "active", ct),
                reportsOverTime = points
            });
        });

        // Lists all reports, including closed and returned records, for admin review.
        group.MapGet("/reports", async (AppDb db, CancellationToken ct) =>
        {
            var rows = await db.Reports.AsNoTracking().Include(report => report.User).Include(report => report.Category)
                .Include(report => report.Images).OrderByDescending(report => report.CreatedAt).Take(500).ToListAsync(ct);
            return Results.Ok(rows.Select(ReportSummary.From));
        });

        // Changes a report status; closing a report also invokes image and vector cleanup.
        group.MapPatch("/reports/{id:long}", async (
            ulong id, AdminReportStatusRequest request, AppDb db, ImageCleanup cleanup, CancellationToken ct) =>
        {
            if (request.Status is not ("active" or "closed")) return Results.BadRequest(new { error = "Status must be active or closed." });
            var report = await db.Reports.FirstOrDefaultAsync(entry => entry.Id == id, ct);
            if (report is null) return Results.NotFound();
            report.Status = request.Status;
            await db.SaveChangesAsync(ct);
            if (request.Status == "closed") await cleanup.CleanupReportsAsync(db, [id], ct);
            return Results.Ok(new { report.Id, report.Status });
        });

        // Lists account details without exposing password hashes.
        group.MapGet("/users", async (AppDb db, CancellationToken ct) =>
        {
            var users = await db.Users.AsNoTracking().OrderByDescending(user => user.CreatedAt).Take(500).ToListAsync(ct);
            return Results.Ok(users.Select(user => new UserSummary(user.Id, user.FullName, user.Email, user.Phone, user.AccountStatus, user.CreatedAt)));
        });

        // Enables or disables a user account without adding a role column to the schema.
        group.MapPatch("/users/{id:long}", async (
            ulong id, UserStatusRequest request, AppDb db, CancellationToken ct) =>
        {
            if (request.AccountStatus is not ("active" or "disabled"))
                return Results.BadRequest(new { error = "Account status must be active or disabled." });
            var user = await db.Users.FirstOrDefaultAsync(entry => entry.Id == id, ct);
            if (user is null) return Results.NotFound();
            user.AccountStatus = request.AccountStatus;
            await db.SaveChangesAsync(ct);
            return Results.Ok(new UserSummary(user.Id, user.FullName, user.Email, user.Phone, user.AccountStatus, user.CreatedAt));
        });
    }
}

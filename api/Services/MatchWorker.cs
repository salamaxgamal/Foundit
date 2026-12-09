using Foundit.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Foundit.Api.Services;

public record ReportEvidence(ulong Id, string Description, string Title, string Location, string[] Photos)
{
    public static ReportEvidence From(Report report) => new(report.Id,
        string.IsNullOrWhiteSpace(report.Description) ? report.ItemName : report.Description[..Math.Min(report.Description.Length, 4000)],
        report.ItemName, report.LocationText, report.Images.Take(8).Select(i => Path.GetFileName(i.StoragePath)).ToArray());
}

public record ReportScore(ulong Id, decimal Score, string Reason);

public sealed class MatchWorker(IServiceScopeFactory scopeFactory, ILogger<MatchWorker> logger) : BackgroundService
{
    public static Task Enqueue(AppDb db, ulong id, CancellationToken ct) =>
        db.Database.ExecuteSqlInterpolatedAsync(
            $"INSERT INTO report_match_queue (report_id) VALUES ({id}) ON DUPLICATE KEY UPDATE revision=revision+1, retry_after=NULL", ct);

    protected override async Task ExecuteAsync(CancellationToken ct)
    {
        while (!ct.IsCancellationRequested)
        {
            using var scope = scopeFactory.CreateScope();
            var db = scope.ServiceProvider.GetRequiredService<AppDb>();
            MatchWork? job = null;
            try
            {
                job = await db.MatchQueue.AsNoTracking().Where(w => w.Processed < w.Revision &&
                    (w.RetryAfter == null || w.RetryAfter <= DateTime.UtcNow)).OrderBy(w => w.ReportId).FirstOrDefaultAsync(ct);
                if (job == null)
                {
                    await Task.Delay(1200, ct);
                    continue;
                }
                var ai = scope.ServiceProvider.GetRequiredService<AiClient>();
                var mediaIndexer = scope.ServiceProvider.GetRequiredService<ReportMediaIndexer>();
                await Evaluate(db, ai, mediaIndexer, job.ReportId, ct);
                await db.MatchQueue.Where(w => w.ReportId == job.ReportId && w.Processed < job.Revision)
                    .ExecuteUpdateAsync(s => s.SetProperty(w => w.Processed, job.Revision).SetProperty(w => w.RetryAfter, (DateTime?)null), ct);
            }
            catch (Exception ex) when (!ct.IsCancellationRequested)
            {
                logger.LogWarning(ex, "Matching report {Id} will be retried", job?.ReportId);
                if (job != null)
                {
                    try { await db.MatchQueue.Where(w => w.ReportId == job.ReportId && w.Revision == job.Revision)
                        .ExecuteUpdateAsync(s => s.SetProperty(w => w.RetryAfter, DateTime.UtcNow.AddSeconds(30)), ct); }
                    catch (Exception retryError) { logger.LogWarning(retryError, "Could not record retry time"); }
                }
                await Task.Delay(2000, ct);
            }
        }
    }

    private static async Task Evaluate(AppDb db, AiClient ai, ReportMediaIndexer mediaIndexer, ulong id, CancellationToken ct)
    {
        var active = db.Reports.AsNoTracking().Where(r => r.Status == "active" || r.Status == "matched").Include(r => r.Images);
        var source = await active.SingleOrDefaultAsync(r => r.Id == id, ct);
        if (source == null) return;
        await mediaIndexer.SyncAsync(db, source, ct);
        ulong after = 0;
        while (true)
        {
            var batch = await active.Where(r => r.Id > after && r.ReportType != source.ReportType && r.UserId != source.UserId)
                .OrderBy(r => r.Id).Take(48).ToListAsync(ct);
            if (batch.Count == 0) return;
            foreach (var candidate in batch) await mediaIndexer.SyncAsync(db, candidate, ct);
            var scores = await ai.CompareAsync(ReportEvidence.From(source), batch.Select(ReportEvidence.From).ToArray(), ct);
            foreach (var score in scores)
            {
                var target = batch.FirstOrDefault(r => r.Id == score.Id);
                if (target == null || score.Reason is not ("description" or "description_image")) continue;
                var lost = source.ReportType == "lost" ? source : target;
                var found = source.ReportType == "found" ? source : target;
                await StoreSuggestion(db, lost, found, score, ct);
            }
            after = batch[^1].Id;
        }
    }

    private static async Task StoreSuggestion(AppDb db, Report lost, Report found, ReportScore score, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        await using var tx = await db.Database.BeginTransactionAsync(ct);
        // Lock the pair before touching its suggestion or notifications. A second run reuses it.
        var reports = await db.Reports.FromSqlInterpolated($"SELECT * FROM reports WHERE id IN ({lost.Id},{found.Id}) ORDER BY id FOR UPDATE").ToListAsync(ct);
        if (reports.Count != 2 || reports.Any(r => r.Status is not ("active" or "matched"))) return;
        var match = await db.Matches.SingleOrDefaultAsync(m => m.LostReportId == lost.Id && m.FoundReportId == found.Id, ct);
        if (match != null && match.MatchStatus != "suggested") return;
        if (match == null)
        {
            match = new ItemMatch { LostReportId = lost.Id, FoundReportId = found.Id, MatchStatus = "suggested" };
            db.Matches.Add(match);
            foreach (var owner in reports)
            {
                if (!await db.Preferences.AnyAsync(p => p.UserId == owner.UserId && !p.NotifyMatches, ct))
                    db.Notifications.Add(new Notification { UserId = owner.UserId, Match = match, NotificationType = "new_match",
                        Title = "A possible match was found", Body = owner.ItemName });
            }
        }
        match.SimilarityScore = Math.Clamp(score.Score, 0m, 100m);
        match.ModelName = "semantic";
        match.ModelVersion = score.Reason;
        match.EvaluatedAt = DateTime.UtcNow;
        foreach (var report in reports) report.Status = "matched";
        await db.SaveChangesAsync(ct);
        await tx.CommitAsync(ct);
        db.ChangeTracker.Clear();
    }
}

using Foundit.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Foundit.Api.Services;

public sealed class ImageCleanup(
    IConfiguration configuration,
    AiClient ai,
    ILogger<ImageCleanup> logger)
{
    // Deletes physical files, database rows, and FAISS vectors together for reports that no longer need photos.
    public async Task CleanupReportsAsync(AppDb db, IEnumerable<ulong> reportIds, CancellationToken ct)
    {
        var ids = reportIds.Distinct().ToArray();
        if (ids.Length == 0) return;

        var rows = await db.ReportImages.Where(image => ids.Contains(image.ReportId)).ToListAsync(ct);
        var root = configuration["Storage:UploadsPath"] ?? "/app/uploads";
        foreach (var row in rows)
        {
            var safeName = Path.GetFileName(row.StoragePath);
            var path = Path.Combine(root, safeName);
            if (File.Exists(path)) File.Delete(path);
        }
        db.ReportImages.RemoveRange(rows);
        await db.SaveChangesAsync(ct);

        foreach (var id in ids)
        {
            try { await ai.DeleteItemAsync(id, ct); }
            catch (Exception ex)
            {
                logger.LogError(ex, "Could not remove report {ReportId} from the AI index.", id);
                throw;
            }
        }
    }
}

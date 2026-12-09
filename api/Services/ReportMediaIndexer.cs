using System.Security.Cryptography;
using System.Text;
using Foundit.Api.Data;
using Microsoft.EntityFrameworkCore;

namespace Foundit.Api.Services;

public sealed class ReportMediaIndexer(IConfiguration configuration, AiClient ai)
{
    public async Task SyncAsync(AppDb db, Report report, CancellationToken ct)
    {
        var images = report.Images.OrderBy(image => image.Id).Take(8).ToArray();
        if (images.Length == 0) return;

        var signature = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(
            string.Join("\n", images.Select(image => $"{image.Id}:{Path.GetFileName(image.StoragePath)}:{image.FileSizeBytes}")))));
        var existing = await db.ReportAiMedia.AsNoTracking()
            .Where(media => media.ReportId == report.Id)
            .Select(media => media.PhotoSignature)
            .FirstOrDefaultAsync(ct);
        if (existing == signature) return;

        var uploadRoot = configuration["Storage:UploadsPath"] ?? "/app/uploads";
        var files = images.Select(image => new AiFile(
            Path.Combine(uploadRoot, Path.GetFileName(image.StoragePath)),
            Path.GetFileName(image.StoragePath))).ToArray();
        await ai.AddItemAsync(report.Id, files, report.ReportType == "found", ct);

        var sync = await db.ReportAiMedia.SingleOrDefaultAsync(media => media.ReportId == report.Id, ct);
        if (sync is null)
            db.ReportAiMedia.Add(new ReportAiMedia { ReportId = report.Id, PhotoSignature = signature });
        else
            sync.PhotoSignature = signature;
        await db.SaveChangesAsync(ct);
    }
}

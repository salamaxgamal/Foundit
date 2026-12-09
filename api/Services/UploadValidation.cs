namespace Foundit.Api.Services;

public sealed record UploadedImage(byte[] Bytes, string MimeType, string Extension, string OriginalName);

public static class UploadValidation
{
    public const int MaxBytes = 5 * 1024 * 1024;

    public static async Task<UploadedImage> ReadAsync(IFormFile file, CancellationToken ct)
    {
        if (file.Length <= 0 || file.Length > MaxBytes)
            throw new InvalidDataException("Each image must be between 1 byte and 5 MB.");
        await using var input = file.OpenReadStream();
        using var output = new MemoryStream();
        await input.CopyToAsync(output, ct);
        if (output.Length > MaxBytes) throw new InvalidDataException("Each image must be at most 5 MB.");
        var bytes = output.ToArray();
        var mime = DetectMime(bytes);
        if (mime is null) throw new InvalidDataException("Only valid JPG, PNG, and WEBP images are supported.");
        var ext = mime switch { "image/jpeg" => ".jpg", "image/png" => ".png", _ => ".webp" };
        return new UploadedImage(bytes, mime, ext, Path.GetFileName(file.FileName));
    }

    private static string? DetectMime(byte[] b)
    {
        if (b.Length >= 3 && b[0] == 0xff && b[1] == 0xd8 && b[2] == 0xff) return "image/jpeg";
        if (b.Length >= 8 && b[0] == 0x89 && b[1] == 0x50 && b[2] == 0x4e && b[3] == 0x47
            && b[4] == 0x0d && b[5] == 0x0a && b[6] == 0x1a && b[7] == 0x0a) return "image/png";
        if (b.Length >= 12 && b[0] == 0x52 && b[1] == 0x49 && b[2] == 0x46 && b[3] == 0x46
            && b[8] == 0x57 && b[9] == 0x45 && b[10] == 0x42 && b[11] == 0x50) return "image/webp";
        return null;
    }
}

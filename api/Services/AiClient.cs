using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace Foundit.Api.Services;

public sealed class AiClient(HttpClient http)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web)
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<ReportScore[]> CompareAsync(ReportEvidence source, ReportEvidence[] candidates, CancellationToken ct)
    {
        using var response = await http.PostAsJsonAsync("/compare", new { source, candidates }, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<ReportScore[]>(JsonOptions, ct)
            ?? throw new InvalidDataException("The text comparison service returned an empty response.");
    }

    public async Task AddItemAsync(ulong reportId, IReadOnlyList<AiFile> files, bool index, CancellationToken ct)
    {
        using var content = new MultipartFormDataContent();
        content.Add(new StringContent(JsonSerializer.Serialize(files.Select(file => file.Ref))), "refs");
        content.Add(new StringContent(index ? "true" : "false"), "index");
        foreach (var file in files)
        {
            var stream = File.OpenRead(file.FullPath);
            var part = new StreamContent(stream);
            part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
            content.Add(part, "images", Path.GetFileName(file.Ref));
        }
        using var response = await http.PostAsync($"/items/{reportId}", content, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task DeleteItemAsync(ulong reportId, IReadOnlyList<string> refs, CancellationToken ct)
    {
        using var request = new HttpRequestMessage(HttpMethod.Delete, $"/items/{reportId}")
        {
            Content = JsonContent.Create(new { refs })
        };
        using var response = await http.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();
    }

    public async Task<IReadOnlyList<AiSearchResult>> SearchAsync(
        byte[] image, string filename, int topK, double minPercent, CancellationToken ct)
    {
        using var content = new MultipartFormDataContent();
        var part = new ByteArrayContent(image);
        part.Headers.ContentType = new MediaTypeHeaderValue("application/octet-stream");
        content.Add(part, "image", filename);
        content.Add(new StringContent(topK.ToString()), "top_k");
        content.Add(new StringContent(minPercent.ToString(System.Globalization.CultureInfo.InvariantCulture)), "min_percent");
        using var response = await http.PostAsync("/search", content, ct);
        response.EnsureSuccessStatusCode();
        return await response.Content.ReadFromJsonAsync<IReadOnlyList<AiSearchResult>>(JsonOptions, ct)
            ?? Array.Empty<AiSearchResult>();
    }
}

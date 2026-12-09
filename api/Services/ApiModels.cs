using Foundit.Api.Data;

namespace Foundit.Api.Services;

public sealed record ImageSummary(ulong Id, string Url, bool IsPrimary);
public sealed record ReportSummary(
    ulong Id, ulong UserId, string OwnerName, ulong? CategoryId, string? CategoryName,
    string ReportType, string ItemName, string? Description, string LocationText,
    decimal? Latitude, decimal? Longitude, DateOnly EventDate, string Status,
    DateTime CreatedAt, IReadOnlyList<ImageSummary> Images)
{
    public static ReportSummary From(Report report) => new(
        report.Id, report.UserId, report.User?.FullName ?? "", report.CategoryId, report.Category?.Name,
        report.ReportType, report.ItemName, report.Description, report.LocationText,
        report.Latitude, report.Longitude, report.EventDate, report.Status, report.CreatedAt,
        report.Images.OrderByDescending(image => image.IsPrimary)
            .ThenBy(image => image.Id)
            .Select(image => new ImageSummary(image.Id, $"/api/reports/{report.Id}/images/{image.Id}", image.IsPrimary))
            .ToArray());
}
public sealed record CategorySummary(ulong Id, string Name);
public sealed record UserSummary(ulong Id, string FullName, string Email, string? Phone, string AccountStatus, DateTime CreatedAt);
public sealed record MatchSummary(
    ulong Id, ulong LostReportId, ulong FoundReportId, decimal SimilarityScore, string MatchStatus,
    string? ModelName, string? ModelVersion, DateTime CreatedAt, ReportSummary LostReport, ReportSummary FoundReport)
{
    public string? MatchReason => ModelVersion is "description" or "description_image" ? ModelVersion : ModelName == "clip-ViT-B-32" ? "image" : null;
    public static MatchSummary From(ItemMatch match) => new(
        match.Id, match.LostReportId, match.FoundReportId, match.SimilarityScore, match.MatchStatus,
        match.ModelName, match.ModelVersion, match.CreatedAt, ReportSummary.From(match.LostReport), ReportSummary.From(match.FoundReport));
}
public sealed record NotificationSummary(
    ulong Id, ulong? MatchId, string NotificationType, string Title, string Body, DateTime? ReadAt, DateTime CreatedAt);
public sealed record MessageSummary(
    ulong Id, ulong MatchId, ulong SenderId, string SenderName, ulong RecipientId,
    string MessageBody, DateTime? ReadAt, DateTime SentAt);
public sealed record AiFile(string FullPath, string Ref);
public sealed record AiSearchResult(
    [property: System.Text.Json.Serialization.JsonPropertyName("item_id")] string ItemId,
    double Percent,
    double Cosine,
    [property: System.Text.Json.Serialization.JsonPropertyName("best_image")] string BestImage);
public sealed record RegisterRequest(string FullName, string Email, string Password, string? Phone);
public sealed record LoginRequest(string Email, string Password);
public sealed record ProfileUpdateRequest(string FullName, string? Phone, string? CurrentPassword, string? NewPassword, string? Language, bool? NotifyMatches, bool? NotifyUpdates, bool? AllowLocation);
public sealed record ReportCreateRequest(
    string ReportType, string ItemName, string? Description, ulong? CategoryId,
    string LocationText, decimal? Latitude, decimal? Longitude, DateOnly EventDate);
public sealed record ReportStatusRequest(string Status);
public sealed record ClaimRequest(ulong LostReportId, ulong FoundReportId);
public sealed record MessageRequest(string MessageBody);
public sealed record UserStatusRequest(string AccountStatus);
public sealed record AdminReportStatusRequest(string Status);

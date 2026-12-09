using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Foundit.Api.Data;

[Table("users")]
public sealed class User
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public ulong Id { get; set; }
    [Required, MaxLength(150), Column("full_name")]
    public string FullName { get; set; } = "";
    [Required, MaxLength(255), Column("email")]
    public string Email { get; set; } = "";
    [Required, MaxLength(255), Column("password_hash")]
    public string PasswordHash { get; set; } = "";
    [MaxLength(30), Column("phone")]
    public string? Phone { get; set; }
    [Required, Column("account_status", TypeName = "enum('active','disabled')")]
    public string AccountStatus { get; set; } = "active";
    [Column("created_at", TypeName = "timestamp")]
    public DateTime CreatedAt { get; set; }
    [Column("updated_at", TypeName = "timestamp")]
    public DateTime UpdatedAt { get; set; }
    public ICollection<Report> Reports { get; set; } = new List<Report>();
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
    public ICollection<Message> SentMessages { get; set; } = new List<Message>();
    public ICollection<Message> ReceivedMessages { get; set; } = new List<Message>();
}

[Table("categories")]
public sealed class Category
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public ulong Id { get; set; }
    [Required, MaxLength(100), Column("name")]
    public string Name { get; set; } = "";
    [Column("created_at", TypeName = "timestamp")]
    public DateTime CreatedAt { get; set; }
    public ICollection<Report> Reports { get; set; } = new List<Report>();
}

[Table("reports")]
public sealed class Report
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public ulong Id { get; set; }
    [Column("user_id")]
    public ulong UserId { get; set; }
    [Column("category_id")]
    public ulong? CategoryId { get; set; }
    [Required, Column("report_type", TypeName = "enum('lost','found')")]
    public string ReportType { get; set; } = "lost";
    [Required, MaxLength(150), Column("item_name")]
    public string ItemName { get; set; } = "";
    [Column("description", TypeName = "text")]
    public string? Description { get; set; }
    [Required, MaxLength(255), Column("location_text")]
    public string LocationText { get; set; } = "";
    [Column("latitude", TypeName = "decimal(10,7)")]
    public decimal? Latitude { get; set; }
    [Column("longitude", TypeName = "decimal(10,7)")]
    public decimal? Longitude { get; set; }
    [Column("event_date", TypeName = "date")]
    public DateOnly EventDate { get; set; }
    [Required, Column("status", TypeName = "enum('active','matched','returned','closed')")]
    public string Status { get; set; } = "active";
    [Column("created_at", TypeName = "timestamp")]
    public DateTime CreatedAt { get; set; }
    [Column("updated_at", TypeName = "timestamp")]
    public DateTime UpdatedAt { get; set; }
    public User User { get; set; } = null!;
    public Category? Category { get; set; }
    public ICollection<ReportImage> Images { get; set; } = new List<ReportImage>();
    public ICollection<ItemMatch> LostMatches { get; set; } = new List<ItemMatch>();
    public ICollection<ItemMatch> FoundMatches { get; set; } = new List<ItemMatch>();
}

[Table("report_images")]
public sealed class ReportImage
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public ulong Id { get; set; }
    [Column("report_id")]
    public ulong ReportId { get; set; }
    [Required, MaxLength(500), Column("storage_path")]
    public string StoragePath { get; set; } = "";
    [MaxLength(255), Column("original_file_name")]
    public string? OriginalFileName { get; set; }
    [Required, MaxLength(100), Column("mime_type")]
    public string MimeType { get; set; } = "";
    [Column("file_size_bytes", TypeName = "bigint unsigned")]
    public ulong FileSizeBytes { get; set; }
    [Column("is_primary")]
    public bool IsPrimary { get; set; }
    [Column("uploaded_at", TypeName = "timestamp")]
    public DateTime UploadedAt { get; set; }
    public Report Report { get; set; } = null!;
}

[Table("report_ai_media")]
public sealed class ReportAiMedia
{
    [Key, Column("report_id")]
    public ulong ReportId { get; set; }
    [Required, MaxLength(64), Column("photo_signature")]
    public string PhotoSignature { get; set; } = "";
    [Column("updated_at", TypeName = "timestamp")]
    public DateTime UpdatedAt { get; set; }
}

[Table("matches")]
public sealed class ItemMatch
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public ulong Id { get; set; }
    [Column("lost_report_id")]
    public ulong LostReportId { get; set; }
    [Column("found_report_id")]
    public ulong FoundReportId { get; set; }
    [Column("similarity_score", TypeName = "decimal(5,2)")]
    public decimal SimilarityScore { get; set; }
    [Required, Column("match_status", TypeName = "enum('suggested','contacted','confirmed','rejected')")]
    public string MatchStatus { get; set; } = "suggested";
    [MaxLength(150), Column("model_name")]
    public string? ModelName { get; set; }
    [MaxLength(100), Column("model_version")]
    public string? ModelVersion { get; set; }
    [Column("evaluated_at", TypeName = "timestamp")]
    public DateTime EvaluatedAt { get; set; }
    [Column("created_at", TypeName = "timestamp")]
    public DateTime CreatedAt { get; set; }
    [Column("updated_at", TypeName = "timestamp")]
    public DateTime UpdatedAt { get; set; }
    public Report LostReport { get; set; } = null!;
    public Report FoundReport { get; set; } = null!;
    public ICollection<Notification> Notifications { get; set; } = new List<Notification>();
    public ICollection<Message> Messages { get; set; } = new List<Message>();
}

[Table("notifications")]
public sealed class Notification
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public ulong Id { get; set; }
    [Column("user_id")]
    public ulong UserId { get; set; }
    [Column("match_id")]
    public ulong? MatchId { get; set; }
    [Required, Column("notification_type", TypeName = "enum('new_match','new_message','status_update')")]
    public string NotificationType { get; set; } = "status_update";
    [Required, MaxLength(200), Column("title")]
    public string Title { get; set; } = "";
    [Required, Column("body", TypeName = "text")]
    public string Body { get; set; } = "";
    [Column("read_at", TypeName = "timestamp")]
    public DateTime? ReadAt { get; set; }
    [Column("created_at", TypeName = "timestamp")]
    public DateTime CreatedAt { get; set; }
    public User User { get; set; } = null!;
    public ItemMatch? Match { get; set; }
}

[Table("messages")]
public sealed class Message
{
    [Key, DatabaseGenerated(DatabaseGeneratedOption.Identity)]
    public ulong Id { get; set; }
    [Column("match_id")]
    public ulong MatchId { get; set; }
    [Column("sender_id")]
    public ulong SenderId { get; set; }
    [Column("recipient_id")]
    public ulong RecipientId { get; set; }
    [Required, Column("message_body", TypeName = "text")]
    public string MessageBody { get; set; } = "";
    [Column("read_at", TypeName = "timestamp")]
    public DateTime? ReadAt { get; set; }
    [Column("sent_at", TypeName = "timestamp")]
    public DateTime SentAt { get; set; }
    public ItemMatch Match { get; set; } = null!;
    public User Sender { get; set; } = null!;
    public User Recipient { get; set; } = null!;
}

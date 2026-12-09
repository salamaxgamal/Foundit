using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Foundit.Api.Data;

[Table("user_preferences")]
public sealed class UserPreferences
{
    [Key, Column("user_id"), DatabaseGenerated(DatabaseGeneratedOption.None)]
    public ulong UserId { get; set; }
    public string Language { get; set; } = "ar";
    [Column("notify_matches")] public bool NotifyMatches { get; set; } = true;
    [Column("notify_updates")] public bool NotifyUpdates { get; set; } = true;
    [Column("allow_location")] public bool AllowLocation { get; set; }
    public byte[]? Avatar { get; set; }
    [Column("avatar_type")] public string? AvatarType { get; set; }
    [Column("avatar_key")] public string? AvatarKey { get; set; }
    [NotMapped] public string? AvatarUrl => AvatarKey == null ? null : $"/api/auth/avatar/{UserId}/{AvatarKey}";
}

[Table("report_match_queue")]
public sealed class MatchWork
{
    [Key, Column("report_id"), DatabaseGenerated(DatabaseGeneratedOption.None)] public ulong ReportId { get; set; }
    public long Revision { get; set; }
    public long Processed { get; set; }
    [Column("retry_after")] public DateTime? RetryAfter { get; set; }
}

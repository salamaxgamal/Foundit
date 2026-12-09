using Microsoft.EntityFrameworkCore;

namespace Foundit.Api.Data;

public sealed class AppDb(DbContextOptions<AppDb> options) : DbContext(options)
{
    public DbSet<UserPreferences> Preferences => Set<UserPreferences>();
    public DbSet<MatchWork> MatchQueue => Set<MatchWork>();
    public DbSet<User> Users => Set<User>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<ReportImage> ReportImages => Set<ReportImage>();
    public DbSet<ReportAiMedia> ReportAiMedia => Set<ReportAiMedia>();
    public DbSet<ItemMatch> Matches => Set<ItemMatch>();
    public DbSet<Notification> Notifications => Set<Notification>();
    public DbSet<Message> Messages => Set<Message>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<User>(entity =>
        {
            entity.ToTable("users");
            entity.HasIndex(x => x.Email).IsUnique();
            entity.Property(x => x.AccountStatus).HasDefaultValue("active");
            entity.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAdd();
            entity.Property(x => x.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAddOrUpdate();
        });
        modelBuilder.Entity<Category>(entity =>
        {
            entity.ToTable("categories");
            entity.HasIndex(x => x.Name).IsUnique();
            entity.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAdd();
        });
        modelBuilder.Entity<Report>(entity =>
        {
            entity.ToTable("reports");
            entity.HasIndex(x => new { x.ReportType, x.Status });
            entity.HasIndex(x => x.UserId);
            entity.HasIndex(x => x.CategoryId);
            entity.HasIndex(x => x.EventDate);
            entity.Property(x => x.Status).HasDefaultValue("active");
            entity.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAdd();
            entity.Property(x => x.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAddOrUpdate();
            entity.HasOne(x => x.User).WithMany(x => x.Reports).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Category).WithMany(x => x.Reports).HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<ReportImage>(entity =>
        {
            entity.ToTable("report_images");
            entity.HasIndex(x => x.ReportId);
            entity.Property(x => x.IsPrimary).HasDefaultValue(false);
            entity.Property(x => x.UploadedAt).HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAdd();
            entity.HasOne(x => x.Report).WithMany(x => x.Images).HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ReportAiMedia>(entity =>
        {
            entity.ToTable("report_ai_media");
            entity.Property(x => x.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAddOrUpdate();
            entity.HasOne<Report>().WithMany().HasForeignKey(x => x.ReportId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ItemMatch>(entity =>
        {
            entity.ToTable("matches");
            entity.HasIndex(x => new { x.LostReportId, x.FoundReportId }).IsUnique();
            entity.HasIndex(x => new { x.LostReportId, x.SimilarityScore });
            entity.HasIndex(x => new { x.FoundReportId, x.SimilarityScore });
            entity.Property(x => x.MatchStatus).HasDefaultValue("suggested");
            entity.Property(x => x.EvaluatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAdd();
            entity.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAdd();
            entity.Property(x => x.UpdatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAddOrUpdate();
            entity.HasOne(x => x.LostReport).WithMany(x => x.LostMatches).HasForeignKey(x => x.LostReportId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.FoundReport).WithMany(x => x.FoundMatches).HasForeignKey(x => x.FoundReportId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<Notification>(entity =>
        {
            entity.ToTable("notifications");
            entity.HasIndex(x => new { x.UserId, x.ReadAt });
            entity.HasIndex(x => x.MatchId);
            entity.Property(x => x.CreatedAt).HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAdd();
            entity.HasOne(x => x.User).WithMany(x => x.Notifications).HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Match).WithMany(x => x.Notifications).HasForeignKey(x => x.MatchId).OnDelete(DeleteBehavior.SetNull);
        });
        modelBuilder.Entity<Message>(entity =>
        {
            entity.ToTable("messages");
            entity.HasIndex(x => new { x.MatchId, x.SentAt });
            entity.HasIndex(x => new { x.RecipientId, x.ReadAt });
            entity.Property(x => x.SentAt).HasDefaultValueSql("CURRENT_TIMESTAMP").ValueGeneratedOnAdd();
            entity.HasOne(x => x.Match).WithMany(x => x.Messages).HasForeignKey(x => x.MatchId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne(x => x.Sender).WithMany(x => x.SentMessages).HasForeignKey(x => x.SenderId).OnDelete(DeleteBehavior.Restrict);
            entity.HasOne(x => x.Recipient).WithMany(x => x.ReceivedMessages).HasForeignKey(x => x.RecipientId).OnDelete(DeleteBehavior.Restrict);
        });
    }
}

using ExamDesk.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace ExamDesk.Data;

/// <summary>
/// Provider-neutral schema. The desktop demo uses SQLite; the central server uses PostgreSQL with the same model.
/// All queries go through EF Core, which always sends parameterized SQL.
/// </summary>
public class ExamDbContext : DbContext
{
    /// <summary>1 = initial release; 2 = Tests.IsSharedTemplate (teachers' shared library);
    /// 3 = longer MFA secret columns (encrypted with AES-256-GCM on the server).</summary>
    public const int SchemaVersion = 3;

    public ExamDbContext(DbContextOptions<ExamDbContext> options) : base(options) { }

    public DbSet<User> Users => Set<User>();
    public DbSet<UserSession> Sessions => Set<UserSession>();
    public DbSet<Category> Categories => Set<Category>();
    public DbSet<Test> Tests => Set<Test>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<AnswerOption> Options => Set<AnswerOption>();
    public DbSet<TestVersion> TestVersions => Set<TestVersion>();
    public DbSet<AccessCode> AccessCodes => Set<AccessCode>();
    public DbSet<AccessCodeRedemption> AccessCodeRedemptions => Set<AccessCodeRedemption>();
    public DbSet<TestAttempt> Attempts => Set<TestAttempt>();
    public DbSet<AttemptAnswer> AttemptAnswers => Set<AttemptAnswer>();
    public DbSet<AuditEntry> AuditLog => Set<AuditEntry>();
    public DbSet<AppSetting> Settings => Set<AppSetting>();

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // Every DateTime is UTC in the database and comes back marked as UTC (SQLite does not keep the kind).
        configurationBuilder.Properties<DateTime>().HaveConversion<UtcDateTimeConverter>();
        configurationBuilder.Properties<DateTime?>().HaveConversion<UtcDateTimeConverter>();
    }

    private static readonly Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<string?, string?> SecretConverter = new(
        v => ExamDesk.Core.Security.FieldProtector.Protect(v),
        v => ExamDesk.Core.Security.FieldProtector.Unprotect(v));

    private sealed class UtcDateTimeConverter() : Microsoft.EntityFrameworkCore.Storage.ValueConversion.ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : DateTime.SpecifyKind(v, DateTimeKind.Utc),
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));

    protected override void OnModelCreating(ModelBuilder b)
    {
        b.Entity<User>(e =>
        {
            e.HasIndex(x => x.Username).IsUnique();
            e.HasIndex(x => x.StudentNumber);
            e.Property(x => x.Username).HasMaxLength(64).IsRequired();
            e.Property(x => x.FullName).HasMaxLength(200);
            e.Property(x => x.Email).HasMaxLength(254);
            e.Property(x => x.StudentNumber).HasMaxLength(32);
            e.Property(x => x.PasswordHash).HasMaxLength(100);
            // Two-factor secrets are encrypted in the database when a server key is configured (FieldProtector).
            e.Property(x => x.MfaSecret).HasMaxLength(256).HasConversion(SecretConverter);
            e.Property(x => x.PendingMfaSecret).HasMaxLength(256).HasConversion(SecretConverter);
        });

        b.Entity<UserSession>(e =>
        {
            e.HasIndex(x => x.TokenHash).IsUnique();
            e.Property(x => x.TokenHash).HasMaxLength(64);
            e.Property(x => x.Client).HasMaxLength(200);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Category>(e =>
        {
            e.HasIndex(x => x.Name).IsUnique();
            e.Property(x => x.Name).HasMaxLength(100).IsRequired();
            e.Property(x => x.Description).HasMaxLength(500);
        });

        b.Entity<Test>(e =>
        {
            e.Property(x => x.Title).HasMaxLength(200).IsRequired();
            e.Property(x => x.Description).HasMaxLength(2000);
            e.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.SetNull);
            e.HasMany(x => x.Questions).WithOne(x => x.Test!).HasForeignKey(x => x.TestId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<Question>(e =>
        {
            e.HasIndex(x => new { x.TestId, x.ExternalId });
            e.Property(x => x.ExternalId).HasMaxLength(64);
            e.Property(x => x.Text).HasMaxLength(4000).IsRequired();
            e.Property(x => x.Category).HasMaxLength(100);
            e.Property(x => x.Explanation).HasMaxLength(4000);
            e.HasMany(x => x.Options).WithOne(x => x.Question!).HasForeignKey(x => x.QuestionId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<AnswerOption>(e => e.Property(x => x.Text).HasMaxLength(4000).IsRequired());

        b.Entity<TestVersion>(e => e.HasIndex(x => new { x.TestId, x.Version }).IsUnique());

        b.Entity<AccessCode>(e =>
        {
            e.HasIndex(x => x.Code).IsUnique();
            e.Property(x => x.Code).HasMaxLength(16);
            e.HasOne(x => x.Test).WithMany().HasForeignKey(x => x.TestId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<AccessCodeRedemption>(e => e.HasIndex(x => new { x.AccessCodeId, x.UserId }));

        b.Entity<TestAttempt>(e =>
        {
            e.HasIndex(x => new { x.UserId, x.Status });
            // A student can have only one test in progress at a time — enforced by the database, not only by code.
            e.HasIndex(x => x.UserId).IsUnique().HasFilter("\"Status\" = 0").HasDatabaseName("IX_Attempts_OneActivePerUser");
            e.HasIndex(x => x.StartedAt);
            e.HasIndex(x => x.TestId);
            e.Property(x => x.TestTitle).HasMaxLength(200);
            e.HasOne(x => x.Test).WithMany().HasForeignKey(x => x.TestId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne(x => x.User).WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Restrict);
            e.HasMany(x => x.Answers).WithOne().HasForeignKey(x => x.AttemptId).OnDelete(DeleteBehavior.Cascade);
        });

        b.Entity<AttemptAnswer>(e =>
        {
            e.HasIndex(x => new { x.AttemptId, x.QuestionId }).IsUnique();
            e.Property(x => x.SelectedOptionIds).HasMaxLength(200);
        });

        b.Entity<AuditEntry>(e =>
        {
            e.HasIndex(x => x.Timestamp);
            e.HasIndex(x => new { x.Category, x.Timestamp });
            e.Property(x => x.Action).HasMaxLength(64);
            e.Property(x => x.Username).HasMaxLength(64);
            e.Property(x => x.Details).HasMaxLength(2000);
            e.Property(x => x.Client).HasMaxLength(200);
        });

        b.Entity<AppSetting>(e =>
        {
            e.HasKey(x => x.Key);
            e.Property(x => x.Key).HasMaxLength(100);
        });
    }
}

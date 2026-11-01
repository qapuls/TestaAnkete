using Microsoft.EntityFrameworkCore;
using StudentTesting.Api.Domain;

namespace StudentTesting.Api.Data;

public sealed class TestingDbContext(DbContextOptions<TestingDbContext> options) : DbContext(options)
{
    public DbSet<AppUser> Users => Set<AppUser>();
    public DbSet<Quiz> Quizzes => Set<Quiz>();
    public DbSet<Question> Questions => Set<Question>();
    public DbSet<QuizInvite> QuizInvites => Set<QuizInvite>();
    public DbSet<TestAttempt> Attempts => Set<TestAttempt>();
    public DbSet<AttemptAnswer> AttemptAnswers => Set<AttemptAnswer>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<AppUser>()
            .HasIndex(user => user.NormalizedEmail)
            .IsUnique();
        modelBuilder.Entity<AppUser>()
            .HasIndex(user => new { user.EntraTenantId, user.EntraObjectId })
            .IsUnique();

        modelBuilder.Entity<Quiz>()
            .HasMany(quiz => quiz.Questions)
            .WithOne()
            .HasForeignKey(question => question.QuizId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<QuizInvite>()
            .HasIndex(invite => invite.TokenHash)
            .IsUnique();
        modelBuilder.Entity<QuizInvite>()
            .HasIndex(invite => new { invite.QuizId, invite.ExpiresAtUtc });
        modelBuilder.Entity<Quiz>()
            .HasMany(quiz => quiz.Invitations)
            .WithOne()
            .HasForeignKey(invite => invite.QuizId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<TestAttempt>()
            .HasIndex(attempt => attempt.UserId)
            .IsUnique()
            .HasFilter("\"SubmittedAtUtc\" IS NULL");

        modelBuilder.Entity<TestAttempt>()
            .HasMany(attempt => attempt.Answers)
            .WithOne()
            .HasForeignKey(answer => answer.AttemptId)
            .OnDelete(DeleteBehavior.Cascade);

        modelBuilder.Entity<AttemptAnswer>()
            .HasIndex(answer => new { answer.AttemptId, answer.QuestionId })
            .IsUnique();

        modelBuilder.Entity<AuditEvent>()
            .HasIndex(audit => audit.OccurredAtUtc);
    }
}

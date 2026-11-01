namespace StudentTesting.Api.Domain;

public static class Roles
{
    public const string SystemAdministrator = "SystemAdministrator";
    public const string TestAdministrator = "TestAdministrator";
    public const string Teacher = "Teacher";
    public const string Student = "Student";
}

public sealed class AppUser
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Email { get; set; }
    public required string NormalizedEmail { get; set; }
    public required string DisplayName { get; set; }
    public string? StudentId { get; set; }
    public string? PasswordHash { get; set; }
    public string? EntraTenantId { get; set; }
    public string? EntraObjectId { get; set; }
    public required string Role { get; set; }
    public bool IsActive { get; set; } = true;
    public int FailedLoginAttempts { get; set; }
    public DateTimeOffset? LockedUntilUtc { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
}

public sealed class Quiz
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public required string Title { get; set; }
    public int DurationMinutes { get; set; }
    public int MaxAttempts { get; set; } = 1;
    public bool RequiresInvitation { get; set; } = true;
    public bool IsActive { get; set; } = true;
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public ICollection<Question> Questions { get; set; } = new List<Question>();
    public ICollection<QuizInvite> Invitations { get; set; } = new List<QuizInvite>();
}

public sealed class QuizInvite
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuizId { get; set; }
    public required string TokenHash { get; set; }
    public Guid CreatedByUserId { get; set; }
    public DateTimeOffset CreatedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset ExpiresAtUtc { get; set; }
    public Guid? RedeemedByUserId { get; set; }
    public DateTimeOffset? RedeemedAtUtc { get; set; }
}

public sealed class Question
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuizId { get; set; }
    public required string Text { get; set; }
    public required string OptionA { get; set; }
    public required string OptionB { get; set; }
    public required string OptionC { get; set; }
    public required string OptionD { get; set; }
    public required string CorrectOption { get; set; }
}

public sealed class TestAttempt
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid QuizId { get; set; }
    public Guid UserId { get; set; }
    public DateTimeOffset StartedAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public DateTimeOffset EndsAtUtc { get; set; }
    public DateTimeOffset? SubmittedAtUtc { get; set; }
    public int? Score { get; set; }
    public int QuestionCount { get; set; }
    public ICollection<AttemptAnswer> Answers { get; set; } = new List<AttemptAnswer>();
}

public sealed class AttemptAnswer
{
    public Guid Id { get; set; } = Guid.NewGuid();
    public Guid AttemptId { get; set; }
    public Guid QuestionId { get; set; }
    public required string SnapshotQuestionText { get; set; }
    public required string SnapshotOptionA { get; set; }
    public required string SnapshotOptionB { get; set; }
    public required string SnapshotOptionC { get; set; }
    public required string SnapshotOptionD { get; set; }
    public required string SnapshotCorrectOption { get; set; }
    public string? SelectedOption { get; set; }
}

public sealed class AuditEvent
{
    public long Id { get; set; }
    public Guid? UserId { get; set; }
    public required string EventType { get; set; }
    public DateTimeOffset OccurredAtUtc { get; set; } = DateTimeOffset.UtcNow;
    public string? Details { get; set; }
}

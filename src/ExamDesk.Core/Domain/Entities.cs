namespace ExamDesk.Core.Domain;

/// <summary>Access levels. Numeric order is a hierarchy: a higher role includes the rights of lower staff roles.</summary>
public enum UserRole
{
    Student = 0,
    Teacher = 1,
    TestAdministrator = 2,
    SystemAdministrator = 3
}

public enum AttemptStatus
{
    InProgress = 0,
    Submitted = 1,
    TimedOut = 2,
    Abandoned = 3
}

public enum AuditCategory
{
    Authentication = 0,
    TestActivity = 1,
    Administration = 2,
    Content = 3,
    Security = 4,
    DataProtection = 5
}

public class User
{
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Email { get; set; }
    public string? StudentNumber { get; set; }
    public UserRole Role { get; set; }
    public string PasswordHash { get; set; } = "";
    public bool IsActive { get; set; } = true;
    public DateTime? DeactivatedAt { get; set; }
    public int FailedLoginCount { get; set; }
    public DateTime? LockoutUntil { get; set; }
    public bool MustChangePassword { get; set; }
    public bool MfaEnabled { get; set; }
    public string? MfaSecret { get; set; }
    public string? PendingMfaSecret { get; set; }
    public long LastMfaStep { get; set; }
    public bool IsAnonymized { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
}

public class UserSession
{
    public int Id { get; set; }
    public string TokenHash { get; set; } = "";
    public int UserId { get; set; }
    public User? User { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime LastSeenAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public string? Client { get; set; }
}

public class Category
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
}

public class Test
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public int? CategoryId { get; set; }
    public Category? Category { get; set; }
    public int TimeLimitMinutes { get; set; }
    public double? PassThresholdPercent { get; set; }
    public bool ShuffleQuestions { get; set; } = true;
    public bool ShuffleAnswers { get; set; } = true;
    public bool AllowNavigation { get; set; } = true;
    public bool AllowReview { get; set; } = true;
    public int MaxAttempts { get; set; }
    public int QuestionsPerAttempt { get; set; }
    public bool IsPublished { get; set; }
    public bool OpenToAllStudents { get; set; } = true;
    /// <summary>Visible to other teachers in the shared library, who can copy it as a template.</summary>
    public bool IsSharedTemplate { get; set; }
    public DateTime? AvailableFrom { get; set; }
    public DateTime? AvailableUntil { get; set; }
    public int Version { get; set; } = 1;
    public bool IsDeleted { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int? CreatedById { get; set; }
    public List<Question> Questions { get; set; } = new();
}

public class Question
{
    public int Id { get; set; }
    public int TestId { get; set; }
    public Test? Test { get; set; }
    public string ExternalId { get; set; } = "";
    public string Text { get; set; } = "";
    public string? Category { get; set; }
    public string? Explanation { get; set; }
    public int OrderIndex { get; set; }
    public List<AnswerOption> Options { get; set; } = new();
}

public class AnswerOption
{
    public int Id { get; set; }
    public int QuestionId { get; set; }
    public Question? Question { get; set; }
    public string Text { get; set; } = "";
    public bool IsCorrect { get; set; }
    public int OrderIndex { get; set; }
}

/// <summary>Immutable JSON snapshot of a test taken every time its content changes (history / audit).</summary>
public class TestVersion
{
    public int Id { get; set; }
    public int TestId { get; set; }
    public int Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public int? CreatedById { get; set; }
    public string? CreatedByName { get; set; }
    public string SnapshotJson { get; set; } = "";
}

public class AccessCode
{
    public int Id { get; set; }
    public int TestId { get; set; }
    public Test? Test { get; set; }
    public string Code { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public int? CreatedById { get; set; }
    public DateTime ValidUntil { get; set; }
    public int MaxUses { get; set; }
    public int UsedCount { get; set; }
    public bool IsRevoked { get; set; }
}

public class AccessCodeRedemption
{
    public int Id { get; set; }
    public int AccessCodeId { get; set; }
    public int UserId { get; set; }
    public int? AttemptId { get; set; }
    public DateTime RedeemedAt { get; set; }
}

public class TestAttempt
{
    public int Id { get; set; }
    public int TestId { get; set; }
    public Test? Test { get; set; }
    public int UserId { get; set; }
    public User? User { get; set; }
    public int TestVersion { get; set; }
    public string TestTitle { get; set; } = "";
    public DateTime StartedAt { get; set; }
    public DateTime? Deadline { get; set; }
    public DateTime? FinishedAt { get; set; }
    public AttemptStatus Status { get; set; }
    public bool AllowNavigation { get; set; }
    /// <summary>Questions exactly as they were shown (order, options, correct flags) — results stay valid if the test is edited later.</summary>
    public string SnapshotJson { get; set; } = "";
    public int CorrectCount { get; set; }
    public int IncorrectCount { get; set; }
    public int UnansweredCount { get; set; }
    public int TotalQuestions { get; set; }
    public double ScorePercent { get; set; }
    public double? PassThresholdPercent { get; set; }
    public bool? Passed { get; set; }
    public int? AccessCodeId { get; set; }
    public List<AttemptAnswer> Answers { get; set; } = new();
}

public class AttemptAnswer
{
    public int Id { get; set; }
    public int AttemptId { get; set; }
    public int QuestionId { get; set; }
    public string SelectedOptionIds { get; set; } = "";
    public DateTime AnsweredAt { get; set; }
}

public class AuditEntry
{
    public long Id { get; set; }
    public DateTime Timestamp { get; set; }
    public AuditCategory Category { get; set; }
    public string Action { get; set; } = "";
    public bool Success { get; set; } = true;
    public int? UserId { get; set; }
    public string? Username { get; set; }
    public string? Details { get; set; }
    public string? Client { get; set; }
}

public class AppSetting
{
    public string Key { get; set; } = "";
    public string Value { get; set; } = "";
}

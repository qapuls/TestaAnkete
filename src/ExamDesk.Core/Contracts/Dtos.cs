using ExamDesk.Core.Domain;

namespace ExamDesk.Core.Contracts;

// ---------- Authentication ----------

public enum LoginStatus { Success, InvalidCredentials, Locked, MfaRequired, MfaInvalid, Inactive }

public sealed class LoginRequest
{
    public string Username { get; set; } = "";
    public string Password { get; set; } = "";
    public string? MfaCode { get; set; }
}

public sealed class SessionInfo
{
    public string Token { get; set; } = "";
    public int UserId { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public UserRole Role { get; set; }
    public bool MfaEnabled { get; set; }
    public bool MustChangePassword { get; set; }
    public DateTime ExpiresAt { get; set; }
}

public sealed class LoginResult
{
    public LoginStatus Status { get; set; }
    public SessionInfo? Session { get; set; }
    public DateTime? LockedUntil { get; set; }
    public int RemainingAttempts { get; set; }
}

public sealed class ChangePasswordRequest
{
    public string CurrentPassword { get; set; } = "";
    public string NewPassword { get; set; } = "";
}

public sealed class MfaSetupDto
{
    public string Secret { get; set; } = "";
    public string OtpAuthUri { get; set; } = "";
}

public sealed class CodeRequest
{
    public string Code { get; set; } = "";
}

// ---------- Users ----------

public sealed class UserFilter
{
    public string? Query { get; set; }
    public UserRole? Role { get; set; }
    public bool IncludeInactive { get; set; } = true;
}

public sealed class UserDto
{
    /// <summary>Text read by screen readers for a table row (instead of the class name).</summary>
    public override string ToString() => FullName;
    public int Id { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Email { get; set; }
    public string? StudentNumber { get; set; }
    public UserRole Role { get; set; }
    public bool IsActive { get; set; }
    public bool IsLocked { get; set; }
    public bool MfaEnabled { get; set; }
    public bool IsAnonymized { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? LastLoginAt { get; set; }
}

public sealed class UserSaveRequest
{
    public int? Id { get; set; }
    public string Username { get; set; } = "";
    public string FullName { get; set; } = "";
    public string? Email { get; set; }
    public string? StudentNumber { get; set; }
    public UserRole Role { get; set; }
    public bool IsActive { get; set; } = true;
    /// <summary>Required for new users; optional (reset) for existing ones.</summary>
    public string? NewPassword { get; set; }
    public bool MustChangePassword { get; set; }
}

/// <summary>One person from an Excel list (bulk account creation by the system administrator).</summary>
public sealed class UserImportRow
{
    public int RowNumber { get; set; }
    public string FullName { get; set; } = "";
    /// <summary>Empty = generated from the name (e.g. "janis.berzins").</summary>
    public string? Username { get; set; }
    public UserRole Role { get; set; }
    public string? Email { get; set; }
    public string? StudentNumber { get; set; }
}

public sealed class UserImportResultDto
{
    public int RowNumber { get; set; }
    public string FullName { get; set; } = "";
    public string Username { get; set; } = "";
    public UserRole Role { get; set; }
    /// <summary>Shown once so it can be handed out; the user must change it at the first sign-in.</summary>
    public string? TemporaryPassword { get; set; }
    /// <summary>Localization key of the problem when the row was skipped.</summary>
    public string? Error { get; set; }
}

// ---------- Tests ----------

public sealed class CategoryDto
{
    public int Id { get; set; }
    public string Name { get; set; } = "";
    public string? Description { get; set; }
    public int TestCount { get; set; }
}

public sealed class TestSummaryDto
{
    public override string ToString() => Title;
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public int? CategoryId { get; set; }
    public string? CategoryName { get; set; }
    public int QuestionCount { get; set; }
    public int TimeLimitMinutes { get; set; }
    public double? PassThresholdPercent { get; set; }
    public bool IsPublished { get; set; }
    public bool OpenToAllStudents { get; set; }
    public int MaxAttempts { get; set; }
    public int Version { get; set; }
    public int AttemptCount { get; set; }
    public DateTime UpdatedAt { get; set; }
    public int? OwnerId { get; set; }
    public string? OwnerName { get; set; }
    public bool IsSharedTemplate { get; set; }
    /// <summary>The caller may edit, delete and manage access codes for this test.</summary>
    public bool CanEdit { get; set; }
}

public sealed class OptionDto
{
    public int Id { get; set; }
    public string Text { get; set; } = "";
    public bool IsCorrect { get; set; }
}

public sealed class QuestionDto
{
    public int Id { get; set; }
    public string ExternalId { get; set; } = "";
    public string Text { get; set; } = "";
    public string? Category { get; set; }
    public string? Explanation { get; set; }
    public List<OptionDto> Options { get; set; } = new();
}

public sealed class TestDetailDto
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public int? CategoryId { get; set; }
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
    public bool IsSharedTemplate { get; set; }
    public DateTime? AvailableFrom { get; set; }
    public DateTime? AvailableUntil { get; set; }
    public int Version { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<QuestionDto> Questions { get; set; } = new();
}

public sealed class TestVersionDto
{
    public int Version { get; set; }
    public DateTime CreatedAt { get; set; }
    public string? CreatedByName { get; set; }
    public int QuestionCount { get; set; }
}

public enum ImportMode { Merge, Replace }

public sealed class ImportRequest
{
    public int TestId { get; set; }
    public byte[] Content { get; set; } = Array.Empty<byte>();
    public ImportMode Mode { get; set; }
    public bool DryRun { get; set; }
}

public sealed class ImportIssue
{
    public int Row { get; set; }
    public string? Column { get; set; }
    /// <summary>Localization key, e.g. "Import.Error.NoCorrect".</summary>
    public string MessageKey { get; set; } = "";
    public string? Value { get; set; }
}

public sealed class ImportReportDto
{
    public bool Applied { get; set; }
    public int QuestionsRead { get; set; }
    public int Added { get; set; }
    public int Updated { get; set; }
    public int Removed { get; set; }
    public List<ImportIssue> Errors { get; set; } = new();
    public List<ImportIssue> Warnings { get; set; } = new();
}

// ---------- Access codes / QR ----------

public sealed class AccessCodeRequest
{
    public int TestId { get; set; }
    public int ValidMinutes { get; set; } = 60;
    /// <summary>0 = unlimited number of students.</summary>
    public int MaxUses { get; set; }
}

public sealed class AccessCodeDto
{
    public override string ToString() => $"{Code} — {TestTitle}";
    public int Id { get; set; }
    public int TestId { get; set; }
    public string TestTitle { get; set; } = "";
    public string Code { get; set; } = "";
    public string JoinUri { get; set; } = "";
    public DateTime CreatedAt { get; set; }
    public DateTime ValidUntil { get; set; }
    public int MaxUses { get; set; }
    public int UsedCount { get; set; }
    public bool IsRevoked { get; set; }
}

// ---------- Student testing ----------

public sealed class StudentTestDto
{
    public int TestId { get; set; }
    public string Title { get; set; } = "";
    public string? Description { get; set; }
    public string? CategoryName { get; set; }
    public int QuestionCount { get; set; }
    public int TimeLimitMinutes { get; set; }
    public double? PassThresholdPercent { get; set; }
    public int AttemptsUsed { get; set; }
    public int MaxAttempts { get; set; }
    public bool CanStart { get; set; }
    public int? InProgressAttemptId { get; set; }
    public double? BestPercent { get; set; }
    public DateTime? AvailableUntil { get; set; }
    /// <summary>Set when the test was unlocked by an access code.</summary>
    public string? AccessCode { get; set; }
}

public sealed class StartAttemptRequest
{
    public int TestId { get; set; }
    public string? AccessCode { get; set; }
}

public sealed class AttemptOptionDto
{
    public int Id { get; set; }
    public string Text { get; set; } = "";
}

public sealed class AttemptQuestionDto
{
    public int QuestionId { get; set; }
    public int Index { get; set; }
    public string Text { get; set; } = "";
    public string? Category { get; set; }
    public bool IsMultiple { get; set; }
    public List<AttemptOptionDto> Options { get; set; } = new();
    public List<int> SelectedOptionIds { get; set; } = new();
}

public sealed class AttemptSessionDto
{
    public int AttemptId { get; set; }
    public int TestId { get; set; }
    public string TestTitle { get; set; } = "";
    public DateTime StartedAt { get; set; }
    public DateTime? Deadline { get; set; }
    public DateTime ServerNow { get; set; }
    public bool AllowNavigation { get; set; }
    public List<AttemptQuestionDto> Questions { get; set; } = new();
}

public sealed class SaveAnswerRequest
{
    public int QuestionId { get; set; }
    public int[] SelectedOptionIds { get; set; } = Array.Empty<int>();
}

public sealed class AttemptResultDto
{
    public int AttemptId { get; set; }
    public int TestId { get; set; }
    public string TestTitle { get; set; } = "";
    public string StudentName { get; set; } = "";
    public AttemptStatus Status { get; set; }
    public int Correct { get; set; }
    /// <summary>Not correct, including unanswered (kept for exports and statistics).</summary>
    public int Incorrect { get; set; }
    public int Unanswered { get; set; }
    /// <summary>Answered but wrong — what the result screen shows next to "Unanswered", so the numbers add up.</summary>
    [System.Text.Json.Serialization.JsonIgnore] public int AnsweredWrong => Math.Max(0, Incorrect - Unanswered);
    public int Total { get; set; }
    public double Percent { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    public TimeSpan Duration => (FinishedAt ?? StartedAt) - StartedAt;
    public double? PassThresholdPercent { get; set; }
    public bool? Passed { get; set; }
    public bool CanReview { get; set; }
}

public sealed class ReviewOptionDto
{
    public string Text { get; set; } = "";
    public bool IsCorrect { get; set; }
    public bool IsSelected { get; set; }
}

public sealed class ReviewItemDto
{
    public int Index { get; set; }
    public string Text { get; set; } = "";
    public string? Category { get; set; }
    public string? Explanation { get; set; }
    public bool IsCorrect { get; set; }
    public bool IsAnswered { get; set; }
    public bool IsMultiple { get; set; }
    public List<ReviewOptionDto> Options { get; set; } = new();
}

public sealed class AttemptReviewDto
{
    public AttemptResultDto Result { get; set; } = new();
    public List<ReviewItemDto> Items { get; set; } = new();
}

// ---------- Results & reports ----------

public sealed class ResultFilter
{
    public string? StudentQuery { get; set; }
    public int? TestId { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public int Take { get; set; } = 2000;
}

public sealed class ResultRowDto
{
    public override string ToString() => $"{StudentName} — {TestTitle}";
    public int AttemptId { get; set; }
    public int TestId { get; set; }
    public string TestTitle { get; set; } = "";
    public string StudentName { get; set; } = "";
    public string Username { get; set; } = "";
    public string? StudentNumber { get; set; }
    public AttemptStatus Status { get; set; }
    public DateTime StartedAt { get; set; }
    public DateTime? FinishedAt { get; set; }
    public TimeSpan Duration => (FinishedAt ?? StartedAt) - StartedAt;
    public int Correct { get; set; }
    public int Total { get; set; }
    public double Percent { get; set; }
    public bool? Passed { get; set; }
}

public sealed class DashboardDto
{
    public int Students { get; set; }
    public int Tests { get; set; }
    public int PublishedTests { get; set; }
    public int AttemptsLast7Days { get; set; }
    public int ActiveAttempts { get; set; }
    public double? AveragePercent { get; set; }
    public double? PassRate { get; set; }
    public List<ResultRowDto> Recent { get; set; } = new();
}

// ---------- Audit & maintenance ----------

public sealed class AuditFilter
{
    public AuditCategory? Category { get; set; }
    public string? Query { get; set; }
    public DateTime? From { get; set; }
    public DateTime? To { get; set; }
    public bool? OnlyFailures { get; set; }
    public int Take { get; set; } = 1000;
}

public sealed class AuditEntryDto
{
    public override string ToString() => Action;
    public long Id { get; set; }
    public DateTime Timestamp { get; set; }
    public AuditCategory Category { get; set; }
    public string Action { get; set; } = "";
    public bool Success { get; set; }
    public string? Username { get; set; }
    public string? Details { get; set; }
    public string? Client { get; set; }
}

public sealed class RetentionReportDto
{
    public int AnonymizedUsers { get; set; }
    public int DeletedAttempts { get; set; }
    public int DeletedLoginLogs { get; set; }
    public int DeletedAdminLogs { get; set; }
    public int DeletedSecurityLogs { get; set; }
    public int DeletedTestVersions { get; set; }
    public int DeletedSessions { get; set; }
    public DateTime RunAt { get; set; }
}

public sealed class ServerInfoDto
{
    public string Name { get; set; } = "ExamDesk";
    public string Version { get; set; } = "";
    public DateTime ServerTime { get; set; }
}

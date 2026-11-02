namespace StudentTesting.Client.Services;

public static class Roles
{
    public const string SystemAdministrator = "SystemAdministrator";
    public const string TestAdministrator = "TestAdministrator";
    public const string Teacher = "Teacher";
    public const string Student = "Student";
}

public sealed record ApiError(string Error);
public sealed record LoginResponse(string AccessToken, DateTimeOffset ExpiresAtUtc, string DisplayName, string Role);
public sealed record QuizSummary(Guid Id, string Title, int DurationMinutes, int QuestionCount, int MaxAttempts, bool RequiresInvitation);
public sealed record QuizQuestion(Guid Id, string Text, string OptionA, string OptionB, string OptionC, string OptionD, string Kind = "SingleChoice");
public sealed record AttemptQuestion(Guid Id, string Text, string OptionA, string OptionB, string OptionC, string OptionD, string? SelectedOption, string Kind = "SingleChoice");
public sealed record AssessmentRules(string Instructions = "Read each question carefully. You can revisit your answers before submitting.", bool ShuffleQuestions = false, bool ShuffleAnswers = false, int QuestionLimit = 0);
public sealed record AuthoredQuestion(QuizQuestion Question, string CorrectAnswer);
public sealed record AttemptStarted(Guid AttemptId, string QuizTitle, DateTimeOffset StartedAtUtc, DateTimeOffset EndsAtUtc, IReadOnlyList<QuizQuestion> Questions);
public sealed record AttemptInProgress(Guid AttemptId, string QuizTitle, DateTimeOffset StartedAtUtc, DateTimeOffset EndsAtUtc, IReadOnlyList<AttemptQuestion> Questions);
public sealed record AttemptSummary(Guid AttemptId, Guid QuizId, string QuizTitle, DateTimeOffset StartedAtUtc, DateTimeOffset SubmittedAtUtc, int Score, int QuestionCount);
public sealed record QuestionReview(Guid QuestionId, string Question, string? SelectedAnswer, string CorrectAnswer, bool IsCorrect, string Kind = "SingleChoice");
public sealed record AttemptResult(Guid AttemptId, Guid QuizId, string QuizTitle, string StudentName, DateTimeOffset StartedAtUtc, DateTimeOffset SubmittedAtUtc, int Score, int QuestionCount, IReadOnlyList<QuestionReview> Review);
public sealed record StaffResult(Guid Id, Guid QuizId, string StudentName, string Email, string? StudentId, DateTimeOffset StartedAtUtc, DateTimeOffset? SubmittedAtUtc, int? Score, int QuestionCount);
public sealed record InviteCreated(Guid Id, Guid QuizId, string QuizTitle, string Token, DateTimeOffset ExpiresAtUtc);
public sealed record RedeemedInvite(Guid QuizId, string QuizTitle, DateTimeOffset ExpiresAtUtc);
public sealed record DemoUser(Guid Id, string Name, string Email, string Role, bool IsActive);
public sealed record DemoLoginHint(string Role, string Email, string Password);

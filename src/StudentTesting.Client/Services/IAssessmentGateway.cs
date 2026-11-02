namespace StudentTesting.Client.Services;

/// <summary>Transport-independent read boundary. Demo never sends requests to an institution.</summary>
public interface IAssessmentGateway
{
    bool IsDemo { get; }
    Task<IReadOnlyList<QuizSummary>> GetQuizzesAsync(Guid studentId, bool manage);
    Task<IReadOnlyList<AttemptSummary>> GetStudentResultsAsync(Guid studentId);
    Task<IReadOnlyList<StaffResult>> GetStaffResultsAsync();
}

public sealed class DemoAssessmentGateway(DemoWorkspace workspace) : IAssessmentGateway
{
    public bool IsDemo => true;
    public Task<IReadOnlyList<QuizSummary>> GetQuizzesAsync(Guid studentId, bool manage) =>
        Task.FromResult(manage ? workspace.AllQuizzes : workspace.GetAvailableQuizzes(studentId));
    public Task<IReadOnlyList<AttemptSummary>> GetStudentResultsAsync(Guid studentId) =>
        Task.FromResult<IReadOnlyList<AttemptSummary>>(workspace.GetResults(studentId).Select(r =>
            new AttemptSummary(r.AttemptId, r.QuizId, r.QuizTitle, r.StartedAtUtc, r.SubmittedAtUtc, r.Score, r.QuestionCount)).ToArray());
    public Task<IReadOnlyList<StaffResult>> GetStaffResultsAsync() =>
        Task.FromResult<IReadOnlyList<StaffResult>>(workspace.Results.Select(r =>
            new StaffResult(r.AttemptId, r.QuizId, r.StudentName,
                workspace.Users.FirstOrDefault(u => u.Name == r.StudentName)?.Email ?? "sample@demo.invalid",
                null, r.StartedAtUtc, r.SubmittedAtUtc, r.Score, r.QuestionCount)).ToArray());
}

public sealed class ServerAssessmentGateway(ApiClient api) : IAssessmentGateway
{
    public bool IsDemo => false;
    public Task<IReadOnlyList<QuizSummary>> GetQuizzesAsync(Guid studentId, bool manage) =>
        manage ? api.GetManageQuizzesAsync() : api.GetQuizzesAsync();
    public Task<IReadOnlyList<AttemptSummary>> GetStudentResultsAsync(Guid studentId) => api.GetMyResultsAsync();
    public Task<IReadOnlyList<StaffResult>> GetStaffResultsAsync() => api.GetStaffResultsAsync();
}

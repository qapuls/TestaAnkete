namespace ExamDesk.Core.Contracts;

/// <summary>
/// Everything the desktop client can ask of the system. Two implementations exist:
/// a local one (demo mode, SQLite in-process) and a remote one (HTTPS REST to the central server).
/// The UI depends only on this interface, so switching to the server needs no UI changes.
/// </summary>
public interface IExamBackend
{
    bool IsDemo { get; }
    string Endpoint { get; }
    SessionInfo? Session { get; }

    Task<ServerInfoDto> PingAsync();

    // Authentication
    Task<LoginResult> LoginAsync(LoginRequest request);
    Task LogoutAsync();
    Task ChangePasswordAsync(ChangePasswordRequest request);
    Task<MfaSetupDto> BeginMfaSetupAsync();
    Task ConfirmMfaSetupAsync(string code);
    Task DisableMfaAsync(string currentPassword);

    // Users (system administrator)
    Task<List<UserDto>> GetUsersAsync(UserFilter filter);
    Task<UserDto> SaveUserAsync(UserSaveRequest request);
    /// <summary>Bulk account creation from an Excel list; returns the temporary passwords once.</summary>
    Task<List<UserImportResultDto>> ImportUsersAsync(List<UserImportRow> rows);
    Task UnlockUserAsync(int userId);
    Task AnonymizeUserAsync(int userId);

    // Categories & tests (test administrator)
    Task<List<CategoryDto>> GetCategoriesAsync();
    Task<CategoryDto> SaveCategoryAsync(CategoryDto category);
    Task DeleteCategoryAsync(int id);
    Task<List<TestSummaryDto>> GetTestsAsync();
    Task<TestDetailDto> GetTestAsync(int id);
    Task<TestDetailDto> SaveTestAsync(TestDetailDto test);
    Task DeleteTestAsync(int id);
    /// <summary>Copies an own test or a shared template into a new, unpublished test owned by the caller.</summary>
    /// <param name="suffix">Localized word appended to the copy title, e.g. "copy" / "kopija".</param>
    Task<TestDetailDto> CopyTestAsync(int id, string? suffix = null);
    Task<ImportReportDto> ImportQuestionsAsync(ImportRequest request);
    Task<List<TestVersionDto>> GetTestVersionsAsync(int testId);

    // Access codes / QR
    Task<AccessCodeDto> CreateAccessCodeAsync(AccessCodeRequest request);
    Task<List<AccessCodeDto>> GetAccessCodesAsync(int testId);
    Task RevokeAccessCodeAsync(int id);

    // Student
    Task<List<StudentTestDto>> GetAvailableTestsAsync();
    Task<StudentTestDto> RedeemAccessCodeAsync(string code);
    Task<AttemptSessionDto> StartAttemptAsync(StartAttemptRequest request);
    Task<AttemptSessionDto?> GetActiveAttemptAsync();
    Task SaveAnswerAsync(int attemptId, SaveAnswerRequest request);
    Task<AttemptResultDto> SubmitAttemptAsync(int attemptId);
    Task<List<AttemptResultDto>> GetMyResultsAsync();
    Task<AttemptReviewDto> GetAttemptReviewAsync(int attemptId);

    // Results (teacher and above)
    Task<List<ResultRowDto>> SearchResultsAsync(ResultFilter filter);
    Task<DashboardDto> GetDashboardAsync();

    // Audit & data protection (system administrator)
    Task<List<AuditEntryDto>> SearchAuditAsync(AuditFilter filter);
    Task<RetentionReportDto> RunRetentionAsync();
}

using ExamDesk.Core.Contracts;
using ExamDesk.Core.Security;
using ExamDesk.Data;

namespace ExamDesk.Client;

/// <summary>Demo mode: the full business layer runs in-process on a local SQLite database. No server required.</summary>
public sealed class LocalBackend : IExamBackend
{
    private readonly ExamApi _api;
    private readonly string _client = $"{Environment.MachineName} (local)";

    private LocalBackend(ExamApi api, string databasePath)
    {
        _api = api;
        Endpoint = databasePath;
    }

    public bool IsDemo => true;
    public string Endpoint { get; }
    public SessionInfo? Session { get; private set; }

    private CallContext Ctx => new(Session?.Token, _client);

    public static async Task<LocalBackend> CreateAsync(string databasePath, bool seedDemoData = true)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(databasePath)!);
        var factory = SimpleDbContextFactory.ForSqlite(databasePath);
        var hasher = new PasswordHasher();
        await DatabaseInitializer.InitializeAsync(factory);
        if (seedDemoData) await DemoSeeder.SeedIfEmptyAsync(factory, hasher);
        var api = new ExamApi(factory, TimeProvider.System, hasher, new ExamApiOptions());
        await api.RunScheduledRetentionAsync();
        return new LocalBackend(api, databasePath);
    }

    public Task<ServerInfoDto> PingAsync() => Task.FromResult(_api.Ping());

    public async Task<LoginResult> LoginAsync(LoginRequest request)
    {
        var result = await Task.Run(() => _api.LoginAsync(Ctx, request));
        if (result.Session is not null) Session = result.Session;
        return result;
    }

    public async Task LogoutAsync()
    {
        try { await _api.LogoutAsync(Ctx); }
        finally { Session = null; }
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request)
    {
        await Task.Run(() => _api.ChangePasswordAsync(Ctx, request));
        if (Session is not null) Session.MustChangePassword = false;
    }

    public Task<MfaSetupDto> BeginMfaSetupAsync() => Task.Run(() => _api.BeginMfaSetupAsync(Ctx));

    public async Task ConfirmMfaSetupAsync(string code)
    {
        await _api.ConfirmMfaSetupAsync(Ctx, code);
        if (Session is not null) Session.MfaEnabled = true;
    }

    public async Task DisableMfaAsync(string currentPassword)
    {
        await Task.Run(() => _api.DisableMfaAsync(Ctx, currentPassword));
        if (Session is not null) Session.MfaEnabled = false;
    }

    public Task<List<UserDto>> GetUsersAsync(UserFilter filter) => Task.Run(() => _api.GetUsersAsync(Ctx, filter));
    public Task<UserDto> SaveUserAsync(UserSaveRequest request) => Task.Run(() => _api.SaveUserAsync(Ctx, request));
    public Task<List<UserImportResultDto>> ImportUsersAsync(List<UserImportRow> rows) => Task.Run(() => _api.ImportUsersAsync(Ctx, rows));
    public Task UnlockUserAsync(int userId) => Task.Run(() => _api.UnlockUserAsync(Ctx, userId));
    public Task AnonymizeUserAsync(int userId) => Task.Run(() => _api.AnonymizeUserAsync(Ctx, userId));

    public Task<List<CategoryDto>> GetCategoriesAsync() => Task.Run(() => _api.GetCategoriesAsync(Ctx));
    public Task<CategoryDto> SaveCategoryAsync(CategoryDto category) => Task.Run(() => _api.SaveCategoryAsync(Ctx, category));
    public Task DeleteCategoryAsync(int id) => Task.Run(() => _api.DeleteCategoryAsync(Ctx, id));
    public Task<List<TestSummaryDto>> GetTestsAsync() => Task.Run(() => _api.GetTestsAsync(Ctx));
    public Task<TestDetailDto> GetTestAsync(int id) => Task.Run(() => _api.GetTestAsync(Ctx, id));
    public Task<TestDetailDto> SaveTestAsync(TestDetailDto test) => Task.Run(() => _api.SaveTestAsync(Ctx, test));
    public Task DeleteTestAsync(int id) => Task.Run(() => _api.DeleteTestAsync(Ctx, id));
    public Task<TestDetailDto> CopyTestAsync(int id, string? suffix = null) => Task.Run(() => _api.CopyTestAsync(Ctx, id, suffix));
    public Task<ImportReportDto> ImportQuestionsAsync(ImportRequest request) => Task.Run(() => _api.ImportQuestionsAsync(Ctx, request));
    public Task<List<TestVersionDto>> GetTestVersionsAsync(int testId) => Task.Run(() => _api.GetTestVersionsAsync(Ctx, testId));

    public Task<AccessCodeDto> CreateAccessCodeAsync(AccessCodeRequest request) => Task.Run(() => _api.CreateAccessCodeAsync(Ctx, request));
    public Task<List<AccessCodeDto>> GetAccessCodesAsync(int testId) => Task.Run(() => _api.GetAccessCodesAsync(Ctx, testId));
    public Task RevokeAccessCodeAsync(int id) => Task.Run(() => _api.RevokeAccessCodeAsync(Ctx, id));

    public Task<List<StudentTestDto>> GetAvailableTestsAsync() => Task.Run(() => _api.GetAvailableTestsAsync(Ctx));
    public Task<StudentTestDto> RedeemAccessCodeAsync(string code) => Task.Run(() => _api.RedeemAccessCodeAsync(Ctx, code));
    public Task<AttemptSessionDto> StartAttemptAsync(StartAttemptRequest request) => Task.Run(() => _api.StartAttemptAsync(Ctx, request));
    public Task<AttemptSessionDto?> GetActiveAttemptAsync() => Task.Run(() => _api.GetActiveAttemptAsync(Ctx));
    public Task SaveAnswerAsync(int attemptId, SaveAnswerRequest request) => Task.Run(() => _api.SaveAnswerAsync(Ctx, attemptId, request));
    public Task<AttemptResultDto> SubmitAttemptAsync(int attemptId) => Task.Run(() => _api.SubmitAttemptAsync(Ctx, attemptId));
    public Task<List<AttemptResultDto>> GetMyResultsAsync() => Task.Run(() => _api.GetMyResultsAsync(Ctx));
    public Task<AttemptReviewDto> GetAttemptReviewAsync(int attemptId) => Task.Run(() => _api.GetAttemptReviewAsync(Ctx, attemptId));

    public Task<List<ResultRowDto>> SearchResultsAsync(ResultFilter filter) => Task.Run(() => _api.SearchResultsAsync(Ctx, filter));
    public Task<DashboardDto> GetDashboardAsync() => Task.Run(() => _api.GetDashboardAsync(Ctx));

    public Task<List<AuditEntryDto>> SearchAuditAsync(AuditFilter filter) => Task.Run(() => _api.SearchAuditAsync(Ctx, filter));
    public Task<RetentionReportDto> RunRetentionAsync() => Task.Run(() => _api.RunRetentionAsync(Ctx));
}

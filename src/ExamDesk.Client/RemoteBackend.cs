using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using ExamDesk.Core.Contracts;

namespace ExamDesk.Client;

/// <summary>Server mode: talks to the central ExamDesk REST API over HTTPS with a bearer session token.</summary>
public sealed class RemoteBackend : IExamBackend, IDisposable
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    private readonly HttpClient _http;

    /// <param name="certificatePin">
    /// SHA-256 fingerprint of the server certificate. When set, only that exact certificate is accepted
    /// (needed for a school server reached by IP address, e.g. over ZeroTier, with its own certificate);
    /// when empty, the certificate must be trusted by Windows / Android as usual.
    /// </param>
    public RemoteBackend(string baseUrl, HttpMessageHandler? handler = null, string? certificatePin = null)
    {
        if (!Uri.TryCreate(baseUrl.TrimEnd('/') + "/", UriKind.Absolute, out var uri))
            throw new ArgumentException("Invalid server address.", nameof(baseUrl));
        // TLS is mandatory; plain HTTP is accepted only for a developer server on this machine.
        if (uri.Scheme != Uri.UriSchemeHttps && !uri.IsLoopback)
            throw new ArgumentException("The server address must use https://", nameof(baseUrl));

        _http = new HttpClient(handler ?? CreateHandler(NormalizePin(certificatePin)));
        _http.BaseAddress = uri;
        _http.Timeout = TimeSpan.FromSeconds(30);
        _http.DefaultRequestHeaders.UserAgent.ParseAdd($"ExamDesk/{typeof(RemoteBackend).Assembly.GetName().Version?.ToString(3)}");
        Endpoint = uri.ToString();
    }

    public bool IsDemo => false;
    public string Endpoint { get; }
    public SessionInfo? Session { get; private set; }

    public void Dispose() => _http.Dispose();

    // ---------------- certificate pinning ----------------

    public static string? NormalizePin(string? pin)
    {
        if (string.IsNullOrWhiteSpace(pin)) return null;
        var hex = new string(pin.Where(Uri.IsHexDigit).ToArray()).ToUpperInvariant();
        return hex.Length == 64 ? hex : throw new ArgumentException("The certificate fingerprint must be a SHA-256 value (64 hex characters).");
    }

    public static string Fingerprint(System.Security.Cryptography.X509Certificates.X509Certificate cert) =>
        Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(cert.GetRawCertData()));

    /// <summary>Groups the fingerprint as AA:BB:CC… so people can compare it with what the server installer printed.</summary>
    public static string FormatPin(string pin) =>
        string.Join(":", Enumerable.Range(0, pin.Length / 2).Select(i => pin.Substring(i * 2, 2)));

    private static SocketsHttpHandler CreateHandler(string? pin) => new()
    {
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        SslOptions =
        {
            RemoteCertificateValidationCallback = (_, cert, _, errors) =>
                pin is null
                    ? errors == System.Net.Security.SslPolicyErrors.None
                    : cert is not null && string.Equals(Fingerprint(cert), pin, StringComparison.OrdinalIgnoreCase)
        }
    };

    /// <summary>
    /// Connects once without sending anything and reports the server certificate, so the user can compare its
    /// fingerprint with the one shown by the server installer before trusting it ("trust on first use").
    /// </summary>
    public static async Task<ServerCertificateInfo> InspectCertificateAsync(string baseUrl)
    {
        var uri = new Uri(baseUrl.TrimEnd('/') + "/");
        ServerCertificateInfo? info = null;
        using var handler = new SocketsHttpHandler
        {
            SslOptions =
            {
                RemoteCertificateValidationCallback = (_, cert, _, errors) =>
                {
                    if (cert is not null)
                        info = new ServerCertificateInfo(Fingerprint(cert), cert.Subject, errors == System.Net.Security.SslPolicyErrors.None);
                    return true; // inspection only: no credentials or data are sent on this connection
                }
            }
        };
        using var http = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(15) };
        try { using var _ = await http.GetAsync(new Uri(uri, "api/v1/info")); }
        catch (HttpRequestException ex) when (info is null) { throw new ApiException(ApiErrorCode.ServerUnavailable, ex.Message); }
        catch (TaskCanceledException) when (info is null) { throw new ApiException(ApiErrorCode.ServerUnavailable, "Timeout"); }
        return info ?? throw new ApiException(ApiErrorCode.ServerUnavailable, "No certificate");
    }

    // ---------------- transport ----------------

    private async Task<HttpResponseMessage> SendAsync(HttpMethod method, string path, object? body)
    {
        using var request = new HttpRequestMessage(method, path);
        if (Session is not null) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", Session.Token);
        if (body is not null) request.Content = JsonContent.Create(body, body.GetType(), options: Json);
        HttpResponseMessage response;
        try { response = await _http.SendAsync(request); }
        catch (HttpRequestException ex) { throw new ApiException(ApiErrorCode.ServerUnavailable, ex.Message); }
        catch (TaskCanceledException) { throw new ApiException(ApiErrorCode.ServerUnavailable, "Timeout"); }

        if (response.IsSuccessStatusCode) return response;

        ApiErrorBody? error = null;
        try { error = await response.Content.ReadFromJsonAsync<ApiErrorBody>(Json); } catch { /* not a JSON error body */ }
        var code = error?.Code ?? response.StatusCode switch
        {
            HttpStatusCode.Unauthorized => ApiErrorCode.SessionExpired,
            HttpStatusCode.Forbidden => ApiErrorCode.Forbidden,
            HttpStatusCode.NotFound => ApiErrorCode.NotFound,
            HttpStatusCode.TooManyRequests => ApiErrorCode.TooManyRequests,
            >= HttpStatusCode.InternalServerError => ApiErrorCode.ServerUnavailable,
            _ => ApiErrorCode.Unknown
        };
        response.Dispose();
        throw new ApiException(code, error?.Detail);
    }

    private async Task<T> CallAsync<T>(HttpMethod method, string path, object? body = null)
    {
        using var response = await SendAsync(method, path, body);
        if (response.StatusCode == HttpStatusCode.NoContent) return default!;
        return (await response.Content.ReadFromJsonAsync<T>(Json))!;
    }

    private async Task CallAsync(HttpMethod method, string path, object? body = null)
    {
        using var _ = await SendAsync(method, path, body);
    }

    private static readonly HttpMethod Get = HttpMethod.Get, Post = HttpMethod.Post, Put = HttpMethod.Put, Delete = HttpMethod.Delete;

    // ---------------- API ----------------

    public Task<ServerInfoDto> PingAsync() => CallAsync<ServerInfoDto>(Get, "api/v1/info");

    public async Task<LoginResult> LoginAsync(LoginRequest request)
    {
        var result = await CallAsync<LoginResult>(Post, "api/v1/auth/login", request);
        if (result.Session is not null) Session = result.Session;
        return result;
    }

    public async Task LogoutAsync()
    {
        try { await CallAsync(Post, "api/v1/auth/logout"); }
        catch (ApiException) { /* session may already be gone */ }
        finally { Session = null; }
    }

    public async Task ChangePasswordAsync(ChangePasswordRequest request)
    {
        await CallAsync(Post, "api/v1/auth/password", request);
        if (Session is not null) Session.MustChangePassword = false;
    }

    public Task<MfaSetupDto> BeginMfaSetupAsync() => CallAsync<MfaSetupDto>(Post, "api/v1/auth/mfa/setup");

    public async Task ConfirmMfaSetupAsync(string code)
    {
        await CallAsync(Post, "api/v1/auth/mfa/confirm", new CodeRequest { Code = code });
        if (Session is not null) Session.MfaEnabled = true;
    }

    public async Task DisableMfaAsync(string currentPassword)
    {
        await CallAsync(Post, "api/v1/auth/mfa/disable", new CodeRequest { Code = currentPassword });
        if (Session is not null) Session.MfaEnabled = false;
    }

    public Task<List<UserDto>> GetUsersAsync(UserFilter filter) => CallAsync<List<UserDto>>(Post, "api/v1/users/search", filter);
    public Task<UserDto> SaveUserAsync(UserSaveRequest request) => CallAsync<UserDto>(Post, "api/v1/users", request);
    public Task<List<UserImportResultDto>> ImportUsersAsync(List<UserImportRow> rows) => CallAsync<List<UserImportResultDto>>(Post, "api/v1/users/import", rows);
    public Task UnlockUserAsync(int userId) => CallAsync(Post, $"api/v1/users/{userId}/unlock");
    public Task AnonymizeUserAsync(int userId) => CallAsync(Post, $"api/v1/users/{userId}/anonymize");

    public Task<List<CategoryDto>> GetCategoriesAsync() => CallAsync<List<CategoryDto>>(Get, "api/v1/categories");
    public Task<CategoryDto> SaveCategoryAsync(CategoryDto category) => CallAsync<CategoryDto>(Post, "api/v1/categories", category);
    public Task DeleteCategoryAsync(int id) => CallAsync(Delete, $"api/v1/categories/{id}");
    public Task<List<TestSummaryDto>> GetTestsAsync() => CallAsync<List<TestSummaryDto>>(Get, "api/v1/tests");
    public Task<TestDetailDto> GetTestAsync(int id) => CallAsync<TestDetailDto>(Get, $"api/v1/tests/{id}");
    public Task<TestDetailDto> SaveTestAsync(TestDetailDto test) => CallAsync<TestDetailDto>(Post, "api/v1/tests", test);
    public Task DeleteTestAsync(int id) => CallAsync(Delete, $"api/v1/tests/{id}");
    public Task<TestDetailDto> CopyTestAsync(int id, string? suffix = null) =>
        CallAsync<TestDetailDto>(Post, $"api/v1/tests/{id}/copy" + (string.IsNullOrWhiteSpace(suffix) ? "" : "?suffix=" + Uri.EscapeDataString(suffix)));
    public Task<ImportReportDto> ImportQuestionsAsync(ImportRequest request) => CallAsync<ImportReportDto>(Post, $"api/v1/tests/{request.TestId}/import", request);
    public Task<List<TestVersionDto>> GetTestVersionsAsync(int testId) => CallAsync<List<TestVersionDto>>(Get, $"api/v1/tests/{testId}/versions");

    public Task<AccessCodeDto> CreateAccessCodeAsync(AccessCodeRequest request) => CallAsync<AccessCodeDto>(Post, "api/v1/access-codes", request);
    public Task<List<AccessCodeDto>> GetAccessCodesAsync(int testId) => CallAsync<List<AccessCodeDto>>(Get, $"api/v1/tests/{testId}/access-codes");
    public Task RevokeAccessCodeAsync(int id) => CallAsync(Delete, $"api/v1/access-codes/{id}");

    public Task<List<StudentTestDto>> GetAvailableTestsAsync() => CallAsync<List<StudentTestDto>>(Get, "api/v1/student/tests");
    public Task<StudentTestDto> RedeemAccessCodeAsync(string code) => CallAsync<StudentTestDto>(Post, "api/v1/student/redeem", new CodeRequest { Code = code });
    public Task<AttemptSessionDto> StartAttemptAsync(StartAttemptRequest request) => CallAsync<AttemptSessionDto>(Post, "api/v1/attempts", request);
    public Task<AttemptSessionDto?> GetActiveAttemptAsync() => CallAsync<AttemptSessionDto?>(Get, "api/v1/attempts/active");
    public Task SaveAnswerAsync(int attemptId, SaveAnswerRequest request) => CallAsync(Put, $"api/v1/attempts/{attemptId}/answers", request);
    public Task<AttemptResultDto> SubmitAttemptAsync(int attemptId) => CallAsync<AttemptResultDto>(Post, $"api/v1/attempts/{attemptId}/submit");
    public Task<List<AttemptResultDto>> GetMyResultsAsync() => CallAsync<List<AttemptResultDto>>(Get, "api/v1/attempts/mine");
    public Task<AttemptReviewDto> GetAttemptReviewAsync(int attemptId) => CallAsync<AttemptReviewDto>(Get, $"api/v1/attempts/{attemptId}/review");

    public Task<List<ResultRowDto>> SearchResultsAsync(ResultFilter filter) => CallAsync<List<ResultRowDto>>(Post, "api/v1/results/search", filter);
    public Task<DashboardDto> GetDashboardAsync() => CallAsync<DashboardDto>(Get, "api/v1/dashboard");

    public Task<List<AuditEntryDto>> SearchAuditAsync(AuditFilter filter) => CallAsync<List<AuditEntryDto>>(Post, "api/v1/audit/search", filter);
    public Task<RetentionReportDto> RunRetentionAsync() => CallAsync<RetentionReportDto>(Post, "api/v1/maintenance/retention");
}

/// <param name="Fingerprint">SHA-256 of the certificate (64 hex characters).</param>
/// <param name="IsTrusted">True when the operating system already trusts it (e.g. Let's Encrypt for a domain).</param>
public sealed record ServerCertificateInfo(string Fingerprint, string Subject, bool IsTrusted);

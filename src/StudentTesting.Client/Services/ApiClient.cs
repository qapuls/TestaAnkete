using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;

namespace StudentTesting.Client.Services;

public sealed class ApiClient
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly HttpClient _httpClient = new();
    private string? _accessToken;

    public bool HasBaseAddress => _httpClient.BaseAddress is not null;
    public string? BaseAddress => _httpClient.BaseAddress?.ToString().TrimEnd('/');

    public Task ConfigureAsync(string address)
    {
        if (!Uri.TryCreate(address.Trim(), UriKind.Absolute, out var uri) ||
            uri.Scheme is not ("https" or "http") ||
            !string.IsNullOrEmpty(uri.UserInfo) ||
            !string.IsNullOrEmpty(uri.Query) ||
            !string.IsNullOrEmpty(uri.Fragment))
        {
            throw new InvalidOperationException("Enter a valid server address, for example https://tests.example.edu.");
        }

#if !DEBUG
        if (uri.Scheme != Uri.UriSchemeHttps)
            throw new InvalidOperationException("The server address must use HTTPS.");
#else
        if (uri.Scheme != Uri.UriSchemeHttps &&
            !uri.IsLoopback &&
            uri.Host != "10.0.2.2")
            throw new InvalidOperationException("Use HTTPS, or HTTP only for local development.");
#endif

        _httpClient.BaseAddress = new Uri(uri.AbsoluteUri.TrimEnd('/') + "/");
        Preferences.Default.Set("api-base-url", _httpClient.BaseAddress.ToString());
        return Task.CompletedTask;
    }

    public void ClearBaseAddress() => _httpClient.BaseAddress = null;
    public void SetAccessToken(string? token) => _accessToken = token;

    public Task<LoginResponse> LoginAsync(string email, string password) =>
        SendAsync<LoginResponse>(HttpMethod.Post, "api/auth/login", new { email, password }, authenticate: false);

    public Task<LoginResponse> ExchangeMicrosoftTokenAsync(string idToken) =>
        SendAsync<LoginResponse>(HttpMethod.Post, "api/auth/microsoft/exchange", new { idToken }, authenticate: false);

    public Task<IReadOnlyList<QuizSummary>> GetQuizzesAsync() =>
        SendAsync<IReadOnlyList<QuizSummary>>(HttpMethod.Get, "api/quizzes");

    public Task<IReadOnlyList<QuizSummary>> GetManageQuizzesAsync() =>
        SendAsync<IReadOnlyList<QuizSummary>>(HttpMethod.Get, "api/quizzes/manage");

    public Task<AttemptStarted> StartAttemptAsync(Guid quizId) =>
        SendAsync<AttemptStarted>(HttpMethod.Post, $"api/attempts/{quizId}/start", new { });

    public async Task<AttemptInProgress?> GetActiveAttemptAsync()
    {
        using var response = await SendRequestAsync(HttpMethod.Get, "api/attempts/active");
        if (response.StatusCode == HttpStatusCode.NoContent)
            return null;
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<AttemptInProgress>(JsonOptions)
            ?? throw new InvalidOperationException("The server returned an empty active test.");
    }

    public Task<IReadOnlyList<AttemptSummary>> GetMyResultsAsync() =>
        SendAsync<IReadOnlyList<AttemptSummary>>(HttpMethod.Get, "api/attempts/mine");

    public Task SaveAnswersAsync(Guid attemptId, IReadOnlyDictionary<Guid, string?> answers, CancellationToken cancellationToken) =>
        SendNoContentAsync(HttpMethod.Put, $"api/attempts/{attemptId}/answers", new { answers }, cancellationToken);

    public Task SubmitAttemptAsync(Guid attemptId, IReadOnlyDictionary<Guid, string?> answers) =>
        SendNoContentAsync(HttpMethod.Post, $"api/attempts/{attemptId}/submit", new { answers });

    public Task<AttemptResult> GetResultAsync(Guid attemptId) =>
        SendAsync<AttemptResult>(HttpMethod.Get, $"api/attempts/{attemptId}/result");

    public Task<InviteCreated> CreateInviteAsync(Guid quizId, int validForMinutes) =>
        SendAsync<InviteCreated>(HttpMethod.Post, $"api/quizzes/{quizId}/invites", new { validForMinutes });

    public Task<RedeemedInvite> RedeemInviteAsync(string token) =>
        SendAsync<RedeemedInvite>(HttpMethod.Post, "api/invites/redeem", new { token });

    public async Task ChangePasswordAsync(string currentPassword, string newPassword)
    {
        using var response = await SendRequestAsync(
            HttpMethod.Post,
            "api/auth/change-password",
            new { currentPassword, newPassword });
        await EnsureSuccessAsync(response);
    }

    public Task<QuizSummary> CreateQuizAsync(string title, int durationMinutes, int maxAttempts, bool requiresInvitation) =>
        SendAsync<QuizSummary>(HttpMethod.Post, "api/quizzes", new { title, durationMinutes, maxAttempts, requiresInvitation });

    public async Task UpdateQuizAsync(Guid quizId, string title, int durationMinutes, int maxAttempts, bool requiresInvitation)
    {
        using var response = await SendRequestAsync(HttpMethod.Put, $"api/quizzes/{quizId}", new { title, durationMinutes, maxAttempts, requiresInvitation });
        await EnsureSuccessAsync(response);
    }

    public async Task DeactivateQuizAsync(Guid quizId)
    {
        using var response = await SendRequestAsync(HttpMethod.Delete, $"api/quizzes/{quizId}");
        await EnsureSuccessAsync(response);
    }

    public async Task CreateUserAsync(string email, string displayName, string? studentId, string password, string role)
    {
        using var response = await SendRequestAsync(HttpMethod.Post, "api/auth/users", new { email, displayName, studentId, password, role });
        await EnsureSuccessAsync(response);
    }

    public Task<IReadOnlyList<StaffResult>> GetStaffResultsAsync() =>
        SendAsync<IReadOnlyList<StaffResult>>(HttpMethod.Get, "api/admin/results");

    public async Task<string> ExportResultsCsvAsync()
    {
        using var response = await SendRequestAsync(HttpMethod.Get, "api/admin/results/export.csv");
        await EnsureSuccessAsync(response);
        var path = Path.Combine(FileSystem.CacheDirectory, "test-results.csv");
        await File.WriteAllBytesAsync(path, await response.Content.ReadAsByteArrayAsync());
        return path;
    }

    public async Task<string> ExportResultsXlsxAsync()
    {
        using var response = await SendRequestAsync(HttpMethod.Get, "api/admin/results/export.xlsx");
        await EnsureSuccessAsync(response);
        var path = Path.Combine(FileSystem.CacheDirectory, "test-results.xlsx");
        await File.WriteAllBytesAsync(path, await response.Content.ReadAsByteArrayAsync());
        return path;
    }

    public async Task ImportQuizAsync(Guid quizId, FileResult file)
    {
        using var form = new MultipartFormDataContent();
        await using var stream = await file.OpenReadAsync();
        using var content = new StreamContent(stream);
        content.Headers.ContentType = new MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        form.Add(content, "file", file.FileName);
        using var response = await SendRequestAsync(HttpMethod.Post, $"api/quizzes/{quizId}/import", form);
        await EnsureSuccessAsync(response);
    }

    private async Task<T> SendAsync<T>(HttpMethod method, string path, object? body = null, bool authenticate = true)
    {
        using var response = await SendRequestAsync(method, path, body, authenticate);
        await EnsureSuccessAsync(response);
        return await response.Content.ReadFromJsonAsync<T>(JsonOptions)
            ?? throw new InvalidOperationException("The server returned an empty response.");
    }

    private async Task SendNoContentAsync(
        HttpMethod method,
        string path,
        object? body = null,
        CancellationToken cancellationToken = default)
    {
        using var response = await SendRequestAsync(method, path, body, cancellationToken: cancellationToken);
        await EnsureSuccessAsync(response);
    }

    private async Task<HttpResponseMessage> SendRequestAsync(
        HttpMethod method,
        string path,
        object? body = null,
        bool authenticate = true,
        CancellationToken cancellationToken = default)
    {
        if (_httpClient.BaseAddress is null)
            throw new InvalidOperationException("Set the testing server address first.");

        using var request = new HttpRequestMessage(method, path);
        if (body is HttpContent content)
            request.Content = content;
        else if (body is not null)
            request.Content = JsonContent.Create(body, options: JsonOptions);

        if (authenticate && !string.IsNullOrWhiteSpace(_accessToken))
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _accessToken);
        return await _httpClient.SendAsync(request, cancellationToken);
    }

    private static async Task EnsureSuccessAsync(HttpResponseMessage response)
    {
        if (response.IsSuccessStatusCode)
            return;

        var message = $"Server returned {(int)response.StatusCode} ({response.ReasonPhrase}).";
        try
        {
            var apiError = await response.Content.ReadFromJsonAsync<ApiError>(JsonOptions);
            if (!string.IsNullOrWhiteSpace(apiError?.Error))
                message = apiError.Error;
        }
        catch (JsonException)
        {
        }
        throw new HttpRequestException(message, null, response.StatusCode);
    }
}

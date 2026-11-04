using System.Diagnostics;
using ExamDesk.Client;
using ExamDesk.Core.Contracts;
using ExamDesk.Core.Domain;
using ExamDesk.Core.Security;
using ExamDesk.Data;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;

namespace ExamDesk.Tests;

/// <summary>Runs the real REST server in memory (SQLite provider) and drives it through RemoteBackend.</summary>
public sealed class ServerFixture : IAsyncLifetime
{
    public string DbPath { get; } = Path.Combine(Path.GetTempPath(), $"examdesk-server-{Guid.NewGuid():N}.db");
    public WebApplicationFactory<Program> Factory { get; private set; } = null!;

    public ValueTask InitializeAsync()
    {
        Environment.SetEnvironmentVariable("Database__Provider", "Sqlite");
        Environment.SetEnvironmentVariable("ConnectionStrings__ExamDesk", $"Data Source={DbPath};Default Timeout=60");
        Environment.SetEnvironmentVariable("Demo__SeedData", "true");
        Environment.SetEnvironmentVariable("Security__BcryptWorkFactor", "6");
        Environment.SetEnvironmentVariable("RateLimit__RequestsPerMinutePerIp", "100000");
        Environment.SetEnvironmentVariable("RateLimit__LoginsPerMinutePerIp", "100000");
        Factory = new WebApplicationFactory<Program>().WithWebHostBuilder(b => b.UseEnvironment("Development"));
        _ = Factory.Server; // start
        return ValueTask.CompletedTask;
    }

    public RemoteBackend NewClient() => new("http://localhost/", Factory.Server.CreateHandler());

    public async ValueTask DisposeAsync()
    {
        await Factory.DisposeAsync();
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var f in new[] { DbPath, DbPath + "-wal", DbPath + "-shm" })
            try { File.Delete(f); } catch (IOException) { }
    }
}

public class ServerTests(ServerFixture server) : IClassFixture<ServerFixture>
{
    [Fact]
    public async Task Rest_api_round_trip_through_remote_backend()
    {
        using var client = server.NewClient();
        Assert.False(client.IsDemo);
        Assert.NotEmpty((await client.PingAsync()).Version);

        var unauth = await Assert.ThrowsAsync<ApiException>(() => client.GetTestsAsync());
        Assert.Equal(ApiErrorCode.Unauthorized, unauth.Code);

        var login = await client.LoginAsync(new LoginRequest { Username = "student04", Password = "Study#Demo2026" });
        Assert.Equal(LoginStatus.Success, login.Status);
        var tests = await client.GetAvailableTestsAsync();
        Assert.Equal(2, tests.Count);
        Assert.Null(await client.GetActiveAttemptAsync());

        var forbidden = await Assert.ThrowsAsync<ApiException>(() => client.GetUsersAsync(new UserFilter()));
        Assert.Equal(ApiErrorCode.Forbidden, forbidden.Code);

        var attempt = await client.StartAttemptAsync(new StartAttemptRequest { TestId = tests[0].TestId });
        foreach (var q in attempt.Questions)
            await client.SaveAnswerAsync(attempt.AttemptId, new SaveAnswerRequest { QuestionId = q.QuestionId, SelectedOptionIds = new[] { q.Options[0].Id } });
        Assert.Equal(attempt.AttemptId, (await client.GetActiveAttemptAsync())!.AttemptId);
        var result = await client.SubmitAttemptAsync(attempt.AttemptId);
        Assert.Equal(attempt.Questions.Count, result.Total);
        Assert.NotEmpty((await client.GetAttemptReviewAsync(attempt.AttemptId)).Items);
        await client.LogoutAsync();
        Assert.Null(client.Session);
    }

    [Fact]
    public async Task Admin_functions_work_remotely()
    {
        using var client = server.NewClient();
        await client.LoginAsync(new LoginRequest { Username = "testadmin", Password = "Tests#Demo2026" });
        var t = await client.SaveTestAsync(new TestDetailDto { Title = "Remote test" });
        var report = await client.ImportQuestionsAsync(new ImportRequest { TestId = t.Id, Content = ExamDesk.Core.Excel.QuestionTemplateWriter.Create() });
        Assert.True(report.Applied);
        var code = await client.CreateAccessCodeAsync(new AccessCodeRequest { TestId = t.Id, ValidMinutes = 10 });
        Assert.Single(await client.GetAccessCodesAsync(t.Id));
        await client.RevokeAccessCodeAsync(code.Id);
        Assert.NotEmpty(await client.SearchResultsAsync(new ResultFilter()));
        await client.DeleteTestAsync(t.Id);
        var gone = await Assert.ThrowsAsync<ApiException>(() => client.GetTestAsync(t.Id));
        Assert.Equal(ApiErrorCode.NotFound, gone.Code);
    }

    [Fact]
    public async Task Hundred_students_take_a_test_concurrently()
    {
        const int students = 100;
        // Create 100 student accounts directly in the database (fast).
        var factory = (IDbContextFactory<ExamDbContext>)server.Factory.Services.GetService(typeof(IDbContextFactory<ExamDbContext>))!;
        var hasher = new PasswordHasher(6);
        await using (var db = await factory.CreateDbContextAsync())
        {
            var hash = hasher.Hash("Load#Student2026");
            for (var i = 0; i < students; i++)
                db.Users.Add(new User { Username = $"load{i:000}", FullName = $"Load Student {i}", Role = UserRole.Student, PasswordHash = hash, CreatedAt = DateTime.UtcNow });
            await db.SaveChangesAsync();
        }

        var sw = Stopwatch.StartNew();
        var outcomes = await Task.WhenAll(Enumerable.Range(0, students).Select(async i =>
        {
            using var client = server.NewClient();
            var login = await client.LoginAsync(new LoginRequest { Username = $"load{i:000}", Password = "Load#Student2026" });
            if (login.Status != LoginStatus.Success) return -1;
            var available = await client.GetAvailableTestsAsync();
            var attempt = await client.StartAttemptAsync(new StartAttemptRequest { TestId = available.First(t => t.Title.StartsWith("Computer")).TestId });
            foreach (var q in attempt.Questions)
                await client.SaveAnswerAsync(attempt.AttemptId, new SaveAnswerRequest { QuestionId = q.QuestionId, SelectedOptionIds = new[] { q.Options[0].Id } });
            var result = await client.SubmitAttemptAsync(attempt.AttemptId);
            return result.Total;
        }));
        sw.Stop();

        Assert.All(outcomes, total => Assert.Equal(15, total));
        await using (var db = await factory.CreateDbContextAsync())
        {
            Assert.Equal(students, await db.Attempts.CountAsync(a => a.User!.Username.StartsWith("load") && a.Status == AttemptStatus.Submitted));
            Assert.Equal(students * 15, await db.AttemptAnswers.CountAsync(x => db.Attempts.Any(a => a.Id == x.AttemptId && a.User!.Username.StartsWith("load"))));
        }
        TestContext.Current.SendDiagnosticMessage($"100 concurrent students ({students * 18} requests) completed in {sw.Elapsed.TotalSeconds:0.0}s");
    }
}

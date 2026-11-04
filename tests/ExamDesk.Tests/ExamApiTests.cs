using ExamDesk.Core.Contracts;
using ExamDesk.Core.Domain;
using ExamDesk.Core.Security;
using ExamDesk.Data;
using Microsoft.EntityFrameworkCore;

namespace ExamDesk.Tests;

public sealed class ManualClock : TimeProvider
{
    public DateTimeOffset Now { get; set; } = new(2026, 11, 4, 9, 0, 0, TimeSpan.Zero);
    public override DateTimeOffset GetUtcNow() => Now;
    public void Advance(TimeSpan by) => Now += by;
}

/// <summary>A fresh SQLite database with demo data and a fast bcrypt factor per test.</summary>
public sealed class TestEnv : IAsyncDisposable
{
    public string DbPath { get; } = Path.Combine(Path.GetTempPath(), $"examdesk-test-{Guid.NewGuid():N}.db");
    public ManualClock Clock { get; } = new();
    public IDbContextFactory<ExamDbContext> Factory { get; }
    public ExamApi Api { get; }

    private TestEnv()
    {
        Factory = SimpleDbContextFactory.ForSqlite(DbPath);
        Api = new ExamApi(Factory, Clock, new PasswordHasher(4), new ExamApiOptions());
    }

    public static async Task<TestEnv> CreateAsync()
    {
        var env = new TestEnv();
        await DatabaseInitializer.InitializeAsync(env.Factory);
        await DemoSeeder.SeedIfEmptyAsync(env.Factory, new PasswordHasher(4));
        return env;
    }

    public async Task<CallContext> LoginAsync(string username)
    {
        var account = DemoSeeder.Accounts.FirstOrDefault(a => a.Username == username);
        var password = account?.Password ?? "Study#Demo2026";
        var r = await Api.LoginAsync(new CallContext(null, "test"), new LoginRequest { Username = username, Password = password });
        Assert.Equal(LoginStatus.Success, r.Status);
        return new CallContext(r.Session!.Token, "test");
    }

    public async Task<int> TestIdAsync(string titleStart)
    {
        await using var db = await Factory.CreateDbContextAsync();
        return await db.Tests.Where(t => t.Title.StartsWith(titleStart)).Select(t => t.Id).FirstAsync();
    }

    public async ValueTask DisposeAsync()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        foreach (var f in new[] { DbPath, DbPath + "-wal", DbPath + "-shm" })
            try { File.Delete(f); } catch (IOException) { }
        await Task.CompletedTask;
    }
}

public class AuthenticationTests
{
    [Fact]
    public async Task Five_failed_logins_lock_the_account_temporarily()
    {
        await using var env = await TestEnv.CreateAsync();
        var anon = new CallContext(null, "test");
        for (var i = 1; i <= 4; i++)
        {
            var r = await env.Api.LoginAsync(anon, new LoginRequest { Username = "student", Password = "wrong" });
            Assert.Equal(LoginStatus.InvalidCredentials, r.Status);
            Assert.Equal(5 - i, r.RemainingAttempts);
        }
        var fifth = await env.Api.LoginAsync(anon, new LoginRequest { Username = "student", Password = "wrong" });
        Assert.Equal(LoginStatus.Locked, fifth.Status);

        // Even the correct password is refused while locked.
        var locked = await env.Api.LoginAsync(anon, new LoginRequest { Username = "student", Password = "Study#Demo2026" });
        Assert.Equal(LoginStatus.Locked, locked.Status);

        env.Clock.Advance(TimeSpan.FromMinutes(16));
        Assert.Equal(LoginStatus.Success, (await env.Api.LoginAsync(anon, new LoginRequest { Username = "STUDENT ", Password = "Study#Demo2026" })).Status);

        var admin = await env.LoginAsync("admin");
        var audit = await env.Api.SearchAuditAsync(admin, new AuditFilter { Category = AuditCategory.Security });
        Assert.Contains(audit, a => a.Action == "AccountLocked" && a.Username == "student");
    }

    [Fact]
    public async Task Unknown_user_and_password_give_the_same_answer()
    {
        await using var env = await TestEnv.CreateAsync();
        var r = await env.Api.LoginAsync(default, new LoginRequest { Username = "nobody", Password = "x" });
        Assert.Equal(LoginStatus.InvalidCredentials, r.Status);
        Assert.Null(r.Session);
    }

    [Fact]
    public async Task Roles_are_enforced_server_side()
    {
        await using var env = await TestEnv.CreateAsync();
        var student = await env.LoginAsync("student");
        var teacher = await env.LoginAsync("teacher");
        var ex = await Assert.ThrowsAsync<ApiException>(() => env.Api.GetUsersAsync(student, new UserFilter()));
        Assert.Equal(ApiErrorCode.Forbidden, ex.Code);
        await Assert.ThrowsAsync<ApiException>(() => env.Api.SearchResultsAsync(student, new ResultFilter()));
        await Assert.ThrowsAsync<ApiException>(() => env.Api.DeleteTestAsync(teacher, env.TestIdAsync("Computer Science").Result)); // not the owner
        await Assert.ThrowsAsync<ApiException>(() => env.Api.SearchAuditAsync(teacher, new AuditFilter()));
        Assert.NotEmpty(await env.Api.SearchResultsAsync(teacher, new ResultFilter()));
        var anon = await Assert.ThrowsAsync<ApiException>(() => env.Api.GetTestsAsync(new CallContext("forged-token", null)));
        Assert.Equal(ApiErrorCode.SessionExpired, anon.Code);
    }

    [Fact]
    public async Task Sessions_expire_and_logout_revokes()
    {
        await using var env = await TestEnv.CreateAsync();
        var s = await env.LoginAsync("teacher");
        await env.Api.GetTestsAsync(s);
        env.Clock.Advance(TimeSpan.FromHours(9));
        await Assert.ThrowsAsync<ApiException>(() => env.Api.GetTestsAsync(s));

        var s2 = await env.LoginAsync("teacher");
        await env.Api.LogoutAsync(s2);
        await Assert.ThrowsAsync<ApiException>(() => env.Api.GetTestsAsync(s2));
    }

    [Fact]
    public async Task Mfa_is_required_after_enabling()
    {
        await using var env = await TestEnv.CreateAsync();
        var admin = await env.LoginAsync("admin");
        var setup = await env.Api.BeginMfaSetupAsync(admin);
        Assert.StartsWith("otpauth://totp/", setup.OtpAuthUri);
        await Assert.ThrowsAsync<ApiException>(() => env.Api.ConfirmMfaSetupAsync(admin, "000000" == Totp.Compute(setup.Secret, Totp.CurrentStep(env.Clock.Now)) ? "111111" : "000000"));
        await env.Api.ConfirmMfaSetupAsync(admin, Totp.Compute(setup.Secret, Totp.CurrentStep(env.Clock.Now)));

        env.Clock.Advance(TimeSpan.FromMinutes(2));
        var step1 = await env.Api.LoginAsync(default, new LoginRequest { Username = "admin", Password = "Admin#Demo2026" });
        Assert.Equal(LoginStatus.MfaRequired, step1.Status);
        Assert.Null(step1.Session);
        var step2 = await env.Api.LoginAsync(default, new LoginRequest
        {
            Username = "admin", Password = "Admin#Demo2026", MfaCode = Totp.Compute(setup.Secret, Totp.CurrentStep(env.Clock.Now))
        });
        Assert.Equal(LoginStatus.Success, step2.Status);
    }

    [Fact]
    public async Task Password_policy_and_change_flow()
    {
        await using var env = await TestEnv.CreateAsync();
        var admin = await env.LoginAsync("admin");
        var weak = await Assert.ThrowsAsync<ApiException>(() => env.Api.SaveUserAsync(admin, new UserSaveRequest
        {
            Username = "newbie", FullName = "New Student", Role = UserRole.Student, NewPassword = "weak"
        }));
        Assert.Equal(ApiErrorCode.PasswordPolicy, weak.Code);

        await env.Api.SaveUserAsync(admin, new UserSaveRequest
        {
            Username = "newbie", FullName = "New Student", Role = UserRole.Student, NewPassword = "Initial#Pass2026", MustChangePassword = true
        });
        var login = await env.Api.LoginAsync(default, new LoginRequest { Username = "newbie", Password = "Initial#Pass2026" });
        Assert.True(login.Session!.MustChangePassword);
        var ctx = new CallContext(login.Session.Token, "t");
        var blocked = await Assert.ThrowsAsync<ApiException>(() => env.Api.GetAvailableTestsAsync(ctx));
        Assert.Equal(ApiErrorCode.Forbidden, blocked.Code);
        await env.Api.ChangePasswordAsync(ctx, new ChangePasswordRequest { CurrentPassword = "Initial#Pass2026", NewPassword = "Changed#Pass2026" });
        Assert.NotEmpty(await env.Api.GetAvailableTestsAsync(ctx));

        await using var db = await env.Factory.CreateDbContextAsync();
        var stored = await db.Users.FirstAsync(u => u.Username == "newbie");
        Assert.DoesNotContain("Changed#Pass2026", stored.PasswordHash);
        Assert.StartsWith("$2", stored.PasswordHash);
    }

    [Fact]
    public async Task Search_input_is_parameterized()
    {
        await using var env = await TestEnv.CreateAsync();
        var admin = await env.LoginAsync("admin");
        var users = await env.Api.GetUsersAsync(admin, new UserFilter { Query = "' OR 1=1 --" });
        Assert.Empty(users);
        var results = await env.Api.SearchResultsAsync(admin, new ResultFilter { StudentQuery = "x'; DROP TABLE Users; --" });
        Assert.Empty(results);
        Assert.NotEmpty(await env.Api.GetUsersAsync(admin, new UserFilter()));
    }
}

public class TestingFlowTests
{
    [Fact]
    public async Task Full_attempt_scores_correctly_and_hides_answers_until_review()
    {
        await using var env = await TestEnv.CreateAsync();
        var student = await env.LoginAsync("student");
        var testId = await env.TestIdAsync("Computer Science");

        var session = await env.Api.StartAttemptAsync(student, new StartAttemptRequest { TestId = testId });
        Assert.Equal(15, session.Questions.Count);
        Assert.NotNull(session.Deadline);

        // Answer exactly the first 5 questions correctly (looked up from the database like an attacker could not).
        await using (var db = await env.Factory.CreateDbContextAsync())
        {
            var correct = await db.Options.Where(o => o.IsCorrect).Select(o => new { o.QuestionId, o.Id }).ToListAsync();
            foreach (var q in session.Questions.Take(5))
                await env.Api.SaveAnswerAsync(student, session.AttemptId, new SaveAnswerRequest
                {
                    QuestionId = q.QuestionId, SelectedOptionIds = correct.Where(c => c.QuestionId == q.QuestionId).Select(c => c.Id).ToArray()
                });
            // One wrong answer
            var q6 = session.Questions[5];
            var wrong = q6.Options.Select(o => o.Id).First(id => correct.All(c => c.Id != id));
            await env.Api.SaveAnswerAsync(student, session.AttemptId, new SaveAnswerRequest { QuestionId = q6.QuestionId, SelectedOptionIds = new[] { wrong } });
        }

        var result = await env.Api.SubmitAttemptAsync(student, session.AttemptId);
        Assert.Equal(AttemptStatus.Submitted, result.Status);
        Assert.Equal(5, result.Correct);
        Assert.Equal(10, result.Incorrect);
        Assert.Equal(9, result.Unanswered);
        Assert.Equal(15, result.Total);
        Assert.Equal(33.3, result.Percent);
        Assert.False(result.Passed);

        // Answers are frozen after submission; repeated submit returns the same result.
        var closed = await Assert.ThrowsAsync<ApiException>(() => env.Api.SaveAnswerAsync(student, session.AttemptId,
            new SaveAnswerRequest { QuestionId = session.Questions[0].QuestionId, SelectedOptionIds = Array.Empty<int>() }));
        Assert.Equal(ApiErrorCode.AttemptClosed, closed.Code);
        Assert.Equal(5, (await env.Api.SubmitAttemptAsync(student, session.AttemptId)).Correct);

        var review = await env.Api.GetAttemptReviewAsync(student, session.AttemptId);
        Assert.Equal(15, review.Items.Count);
        Assert.Equal(5, review.Items.Count(i => i.IsCorrect));
        Assert.All(review.Items, i => Assert.Contains(i.Options, o => o.IsCorrect));
        Assert.Contains(review.Items, i => i.Explanation is not null);
    }

    [Fact]
    public async Task Only_one_active_attempt_and_resume_after_restart()
    {
        await using var env = await TestEnv.CreateAsync();
        var student = await env.LoginAsync("student");
        var a = await env.Api.StartAttemptAsync(student, new StartAttemptRequest { TestId = await env.TestIdAsync("Computer Science") });
        var ex = await Assert.ThrowsAsync<ApiException>(() => env.Api.StartAttemptAsync(student, new StartAttemptRequest { TestId = env.TestIdAsync("Information Security").Result }));
        Assert.Equal(ApiErrorCode.ActiveAttemptExists, ex.Code);

        await env.Api.SaveAnswerAsync(student, a.AttemptId, new SaveAnswerRequest { QuestionId = a.Questions[0].QuestionId, SelectedOptionIds = new[] { a.Questions[0].Options[0].Id } });

        // "Crash": new login, same attempt with saved answer is returned.
        var again = await env.LoginAsync("student");
        var active = await env.Api.GetActiveAttemptAsync(again);
        Assert.Equal(a.AttemptId, active!.AttemptId);
        Assert.Equal(new[] { a.Questions[0].Options[0].Id }, active.Questions.First(q => q.QuestionId == a.Questions[0].QuestionId).SelectedOptionIds);
        Assert.Equal(a.AttemptId, (await env.Api.StartAttemptAsync(again, new StartAttemptRequest { TestId = a.TestId })).AttemptId);
    }

    [Fact]
    public async Task Time_limit_closes_attempt_with_saved_answers()
    {
        await using var env = await TestEnv.CreateAsync();
        var student = await env.LoginAsync("student");
        var a = await env.Api.StartAttemptAsync(student, new StartAttemptRequest { TestId = await env.TestIdAsync("Information Security") });
        await env.Api.SaveAnswerAsync(student, a.AttemptId, new SaveAnswerRequest { QuestionId = a.Questions[0].QuestionId, SelectedOptionIds = new[] { a.Questions[0].Options[0].Id } });

        env.Clock.Advance(TimeSpan.FromMinutes(16));
        var ex = await Assert.ThrowsAsync<ApiException>(() => env.Api.SaveAnswerAsync(student, a.AttemptId,
            new SaveAnswerRequest { QuestionId = a.Questions[1].QuestionId, SelectedOptionIds = new[] { a.Questions[1].Options[0].Id } }));
        Assert.Equal(ApiErrorCode.TimeExpired, ex.Code);

        var mine = await env.Api.GetMyResultsAsync(student);
        var r = Assert.Single(mine);
        Assert.Equal(AttemptStatus.TimedOut, r.Status);
        Assert.Equal(a.Deadline, r.FinishedAt);
        Assert.Equal(9, r.Unanswered);
    }

    [Fact]
    public async Task Expired_attempts_are_closed_even_if_the_student_never_returns()
    {
        await using var env = await TestEnv.CreateAsync();
        var student = await env.LoginAsync("student");
        var a = await env.Api.StartAttemptAsync(student, new StartAttemptRequest { TestId = await env.TestIdAsync("Information Security") });
        env.Clock.Advance(TimeSpan.FromHours(1));
        var teacher = await env.LoginAsync("teacher");
        var row = (await env.Api.SearchResultsAsync(teacher, new ResultFilter { StudentQuery = "Demo Student" })).Single(r => r.AttemptId == a.AttemptId);
        Assert.Equal(AttemptStatus.TimedOut, row.Status);
    }

    [Fact]
    public async Task Attempt_limit_is_enforced()
    {
        await using var env = await TestEnv.CreateAsync();
        var student = await env.LoginAsync("student");
        var testId = await env.TestIdAsync("Information Security"); // MaxAttempts = 3
        for (var i = 0; i < 3; i++)
        {
            var a = await env.Api.StartAttemptAsync(student, new StartAttemptRequest { TestId = testId });
            await env.Api.SubmitAttemptAsync(student, a.AttemptId);
        }
        var ex = await Assert.ThrowsAsync<ApiException>(() => env.Api.StartAttemptAsync(student, new StartAttemptRequest { TestId = testId }));
        Assert.Equal(ApiErrorCode.AttemptLimitReached, ex.Code);
        Assert.False((await env.Api.GetAvailableTestsAsync(student)).Single(t => t.TestId == testId).CanStart);
    }

    [Fact]
    public async Task Single_choice_rejects_multiple_selection_and_foreign_options()
    {
        await using var env = await TestEnv.CreateAsync();
        var student = await env.LoginAsync("student");
        var a = await env.Api.StartAttemptAsync(student, new StartAttemptRequest { TestId = await env.TestIdAsync("Computer Science") });
        var single = a.Questions.First(q => !q.IsMultiple);
        await Assert.ThrowsAsync<ApiException>(() => env.Api.SaveAnswerAsync(student, a.AttemptId,
            new SaveAnswerRequest { QuestionId = single.QuestionId, SelectedOptionIds = single.Options.Take(2).Select(o => o.Id).ToArray() }));
        await Assert.ThrowsAsync<ApiException>(() => env.Api.SaveAnswerAsync(student, a.AttemptId,
            new SaveAnswerRequest { QuestionId = single.QuestionId, SelectedOptionIds = new[] { 999999 } }));
        // Another student cannot touch this attempt.
        var other = await env.LoginAsync("student02");
        var ex = await Assert.ThrowsAsync<ApiException>(() => env.Api.SubmitAttemptAsync(other, a.AttemptId));
        Assert.Equal(ApiErrorCode.NotFound, ex.Code);
    }

    [Fact]
    public async Task Access_codes_expire_and_cannot_be_reused()
    {
        await using var env = await TestEnv.CreateAsync();
        var admin = await env.LoginAsync("testadmin");
        var student = await env.LoginAsync("student");
        var testId = await env.TestIdAsync("Networking Quiz"); // code-only test

        Assert.DoesNotContain(await env.Api.GetAvailableTestsAsync(student), t => t.TestId == testId);
        var noCode = await Assert.ThrowsAsync<ApiException>(() => env.Api.StartAttemptAsync(student, new StartAttemptRequest { TestId = testId }));
        Assert.Equal(ApiErrorCode.AccessCodeInvalid, noCode.Code);

        var code = await env.Api.CreateAccessCodeAsync(admin, new AccessCodeRequest { TestId = testId, ValidMinutes = 30 });
        Assert.DoesNotContain("student", code.JoinUri, StringComparison.OrdinalIgnoreCase);
        var info = await env.Api.RedeemAccessCodeAsync(student, code.JoinUri.ToLowerInvariant());
        Assert.Equal(testId, info.TestId);

        var a = await env.Api.StartAttemptAsync(student, new StartAttemptRequest { TestId = testId, AccessCode = code.Code });
        await env.Api.SubmitAttemptAsync(student, a.AttemptId);
        var reuse = await Assert.ThrowsAsync<ApiException>(() => env.Api.RedeemAccessCodeAsync(student, code.Code));
        Assert.Equal(ApiErrorCode.AccessCodeUsed, reuse.Code);

        var other = await env.LoginAsync("student02");
        env.Clock.Advance(TimeSpan.FromMinutes(31));
        var expired = await Assert.ThrowsAsync<ApiException>(() => env.Api.RedeemAccessCodeAsync(other, code.Code));
        Assert.Equal(ApiErrorCode.AccessCodeExpired, expired.Code);

        var limited = await env.Api.CreateAccessCodeAsync(admin, new AccessCodeRequest { TestId = testId, ValidMinutes = 30, MaxUses = 1 });
        var s3 = await env.LoginAsync("student03");
        var a3 = await env.Api.StartAttemptAsync(s3, new StartAttemptRequest { TestId = testId, AccessCode = limited.Code });
        var full = await Assert.ThrowsAsync<ApiException>(() => env.Api.RedeemAccessCodeAsync(other, limited.Code));
        Assert.Equal(ApiErrorCode.AccessCodeUsed, full.Code);

        await env.Api.RevokeAccessCodeAsync(admin, limited.Id);
        var revoked = await Assert.ThrowsAsync<ApiException>(() => env.Api.RedeemAccessCodeAsync(s3, limited.Code));
        Assert.Equal(ApiErrorCode.AccessCodeInvalid, revoked.Code);
        Assert.True(a3.AttemptId > 0);
    }

    [Fact]
    public async Task Review_respects_admin_setting()
    {
        await using var env = await TestEnv.CreateAsync();
        var admin = await env.LoginAsync("testadmin");
        var testId = await env.TestIdAsync("Computer Science");
        var test = await env.Api.GetTestAsync(admin, testId);
        test.AllowReview = false;
        await env.Api.SaveTestAsync(admin, test);

        var student = await env.LoginAsync("student");
        var a = await env.Api.StartAttemptAsync(student, new StartAttemptRequest { TestId = testId });
        var result = await env.Api.SubmitAttemptAsync(student, a.AttemptId);
        Assert.False(result.CanReview);
        var ex = await Assert.ThrowsAsync<ApiException>(() => env.Api.GetAttemptReviewAsync(student, a.AttemptId));
        Assert.Equal(ApiErrorCode.ReviewNotAllowed, ex.Code);
        Assert.NotEmpty((await env.Api.GetAttemptReviewAsync(await env.LoginAsync("teacher"), a.AttemptId)).Items);
    }
}

public class AdministrationTests
{
    [Fact]
    public async Task Editing_a_test_creates_versions_and_keeps_old_results_intact()
    {
        await using var env = await TestEnv.CreateAsync();
        var admin = await env.LoginAsync("testadmin");
        var student = await env.LoginAsync("student");
        var testId = await env.TestIdAsync("Computer Science");
        var a = await env.Api.StartAttemptAsync(student, new StartAttemptRequest { TestId = testId });
        var first = a.Questions[0];
        await env.Api.SaveAnswerAsync(student, a.AttemptId, new SaveAnswerRequest { QuestionId = first.QuestionId, SelectedOptionIds = new[] { first.Options[0].Id } });

        var test = await env.Api.GetTestAsync(admin, testId);
        test.Questions.RemoveAt(0);
        test.Questions[0].Text = "Changed text";
        var saved = await env.Api.SaveTestAsync(admin, test);
        Assert.Equal(2, saved.Version);
        Assert.Equal(14, saved.Questions.Count);

        // Saving without changes does not create a new version.
        Assert.Equal(2, (await env.Api.SaveTestAsync(admin, saved)).Version);
        Assert.Equal(new[] { 2, 1 }, (await env.Api.GetTestVersionsAsync(admin, testId)).Select(v => v.Version));

        var result = await env.Api.SubmitAttemptAsync(student, a.AttemptId);
        Assert.Equal(15, result.Total);
    }

    [Fact]
    public async Task Excel_import_validates_merges_and_replaces()
    {
        await using var env = await TestEnv.CreateAsync();
        var admin = await env.LoginAsync("testadmin");
        var created = await env.Api.SaveTestAsync(admin, new TestDetailDto { Title = "Imported test" });

        var bad = ExcelImportTests.Workbook(new[] { "ID", "Question", "Option A", "Option B", "Correct" }, new object[] { "X1", "Q?", "a", "b", "" });
        var rejected = await env.Api.ImportQuestionsAsync(admin, new ImportRequest { TestId = created.Id, Content = bad });
        Assert.False(rejected.Applied);
        Assert.NotEmpty(rejected.Errors);
        Assert.Empty((await env.Api.GetTestAsync(admin, created.Id)).Questions);

        var template = ExamDesk.Core.Excel.QuestionTemplateWriter.Create();
        var dry = await env.Api.ImportQuestionsAsync(admin, new ImportRequest { TestId = created.Id, Content = template, DryRun = true });
        Assert.False(dry.Applied);
        Assert.Equal(3, dry.Added);
        Assert.Empty((await env.Api.GetTestAsync(admin, created.Id)).Questions);

        var applied = await env.Api.ImportQuestionsAsync(admin, new ImportRequest { TestId = created.Id, Content = template });
        Assert.True(applied.Applied);
        Assert.Equal(3, (await env.Api.GetTestAsync(admin, created.Id)).Questions.Count);

        var update = ExcelImportTests.Workbook(new[] { "ID", "Question", "Option A", "Option B", "Correct" },
            new object[] { "Q002", "Updated question", "yes", "no", "B" },
            new object[] { "Q100", "New question", "a", "b", "A" });
        var merged = await env.Api.ImportQuestionsAsync(admin, new ImportRequest { TestId = created.Id, Content = update, Mode = ImportMode.Merge });
        Assert.Equal((1, 1), (merged.Updated, merged.Added));
        var afterMerge = await env.Api.GetTestAsync(admin, created.Id);
        Assert.Equal(new[] { "Q001", "Q002", "Q003", "Q100" }, afterMerge.Questions.Select(q => q.ExternalId));
        Assert.Equal("Updated question", afterMerge.Questions[1].Text);
        Assert.True(afterMerge.Questions[1].Options[1].IsCorrect);

        var replaced = await env.Api.ImportQuestionsAsync(admin, new ImportRequest { TestId = created.Id, Content = update, Mode = ImportMode.Replace });
        Assert.Equal(2, replaced.Removed); // Q001 and Q003
        Assert.Equal(2, (await env.Api.GetTestAsync(admin, created.Id)).Questions.Count);
    }

    [Fact]
    public async Task Retention_anonymizes_and_deletes_expired_data()
    {
        await using var env = await TestEnv.CreateAsync();
        var admin = await env.LoginAsync("admin");
        var users = await env.Api.GetUsersAsync(admin, new UserFilter { Query = "student02" });
        var u = users.Single();
        await env.Api.SaveUserAsync(admin, new UserSaveRequest { Id = u.Id, Username = u.Username, FullName = u.FullName, Role = u.Role, IsActive = false, Email = u.Email, StudentNumber = u.StudentNumber });

        env.Clock.Advance(TimeSpan.FromDays(400));
        var admin2 = await env.LoginAsync("admin");
        var report = await env.Api.RunRetentionAsync(admin2);
        Assert.Equal(1, report.AnonymizedUsers);
        Assert.True(report.DeletedLoginLogs > 0);

        var anonymized = (await env.Api.GetUsersAsync(admin2, new UserFilter())).Single(x => x.Id == u.Id);
        Assert.True(anonymized.IsAnonymized);
        Assert.Null(anonymized.Email);
        Assert.Null(anonymized.StudentNumber);
        // Results remain for statistics (5-year retention) but are no longer linked to a name.
        var results = await env.Api.SearchResultsAsync(admin2, new ResultFilter());
        Assert.Contains(results, r => r.StudentName.StartsWith("Anonymized"));
        Assert.DoesNotContain(results, r => r.Username == "student02");

        env.Clock.Advance(TimeSpan.FromDays(365 * 5));
        var admin3 = await env.LoginAsync("admin");
        var later = await env.Api.RunRetentionAsync(admin3);
        Assert.True(later.DeletedAttempts > 0);
        Assert.Empty(await env.Api.SearchResultsAsync(admin3, new ResultFilter()));
    }

    [Fact]
    public async Task Admin_cannot_lock_themselves_out()
    {
        await using var env = await TestEnv.CreateAsync();
        var admin = await env.LoginAsync("admin");
        var me = (await env.Api.GetUsersAsync(admin, new UserFilter { Query = "admin" })).First(x => x.Username == "admin");
        var ex = await Assert.ThrowsAsync<ApiException>(() => env.Api.SaveUserAsync(admin, new UserSaveRequest
        {
            Id = me.Id, Username = "admin", FullName = me.FullName, Role = UserRole.Teacher, IsActive = true
        }));
        Assert.Equal(ApiErrorCode.Conflict, ex.Code);
    }
}

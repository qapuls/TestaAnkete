using ExamDesk.Core.Contracts;
using ExamDesk.Data;
using Microsoft.EntityFrameworkCore;

namespace ExamDesk.Tests;

public class TeacherTests
{
    [Fact]
    public async Task Teacher_creates_and_manages_own_test_only()
    {
        await using var env = await TestEnv.CreateAsync();
        var teacher = await env.LoginAsync("teacher");
        var own = await env.Api.SaveTestAsync(teacher, new TestDetailDto { Title = "Teacher quiz" });
        var import = await env.Api.ImportQuestionsAsync(teacher, new ImportRequest { TestId = own.Id, Content = ExamDesk.Core.Excel.QuestionTemplateWriter.Create() });
        Assert.True(import.Applied);
        own = await env.Api.GetTestAsync(teacher, own.Id);
        own.IsPublished = true;
        await env.Api.SaveTestAsync(teacher, own);
        var code = await env.Api.CreateAccessCodeAsync(teacher, new AccessCodeRequest { TestId = own.Id, ValidMinutes = 30 });
        Assert.Single(await env.Api.GetAccessCodesAsync(teacher, own.Id));

        var list = await env.Api.GetTestsAsync(teacher);
        var mine = list.Single(t => t.Id == own.Id);
        Assert.True(mine.CanEdit);
        Assert.Equal("Demo Teacher", mine.OwnerName);
        Assert.All(list.Where(t => t.Id != own.Id), t => Assert.False(t.CanEdit));

        // Someone else's test: no reading for editing, no saving, no deleting, no codes.
        var foreign = await env.TestIdAsync("Computer Science");
        Assert.Equal(ApiErrorCode.Forbidden, (await Assert.ThrowsAsync<ApiException>(() => env.Api.GetTestAsync(teacher, foreign))).Code);
        await Assert.ThrowsAsync<ApiException>(() => env.Api.SaveTestAsync(teacher, new TestDetailDto { Id = foreign, Title = "hijack" }));
        await Assert.ThrowsAsync<ApiException>(() => env.Api.DeleteTestAsync(teacher, foreign));

        // As supervisor the teacher may hand out codes for a published test, and sees / revokes only their own codes.
        var testAdmin = await env.LoginAsync("testadmin");
        var adminCode = await env.Api.CreateAccessCodeAsync(testAdmin, new AccessCodeRequest { TestId = foreign, ValidMinutes = 10 });
        var teacherCode = await env.Api.CreateAccessCodeAsync(teacher, new AccessCodeRequest { TestId = foreign, ValidMinutes = 10 });
        Assert.Equal(teacherCode.Id, Assert.Single(await env.Api.GetAccessCodesAsync(teacher, foreign)).Id);
        Assert.Equal(2, (await env.Api.GetAccessCodesAsync(testAdmin, foreign)).Count);
        Assert.Equal(ApiErrorCode.Forbidden, (await Assert.ThrowsAsync<ApiException>(() => env.Api.RevokeAccessCodeAsync(teacher, adminCode.Id))).Code);
        await env.Api.RevokeAccessCodeAsync(teacher, teacherCode.Id);

        // ... but not for someone else's draft.
        var draft = await env.Api.SaveTestAsync(testAdmin, new TestDetailDto { Title = "Admin draft" });
        Assert.Equal(ApiErrorCode.Forbidden, (await Assert.ThrowsAsync<ApiException>(() =>
            env.Api.CreateAccessCodeAsync(teacher, new AccessCodeRequest { TestId = draft.Id, ValidMinutes = 10 }))).Code);

        // The test administrator still manages everything, including the teacher's test.
        Assert.True((await env.Api.GetTestsAsync(testAdmin)).All(t => t.CanEdit));
        await env.Api.RevokeAccessCodeAsync(testAdmin, code.Id);

        // Students can take it.
        var student = await env.LoginAsync("student");
        Assert.Contains(await env.Api.GetAvailableTestsAsync(student), t => t.TestId == own.Id);
    }

    [Fact]
    public async Task Shared_templates_can_be_copied_into_independent_tests()
    {
        await using var env = await TestEnv.CreateAsync();
        var teacher = await env.LoginAsync("teacher");
        var shared = await env.TestIdAsync("Information Security"); // seeded as shared template
        var notShared = await env.TestIdAsync("Computer Science");

        Assert.True((await env.Api.GetTestsAsync(teacher)).Single(t => t.Id == shared).IsSharedTemplate);
        Assert.Equal(ApiErrorCode.Forbidden, (await Assert.ThrowsAsync<ApiException>(() => env.Api.CopyTestAsync(teacher, notShared))).Code);

        var copy = await env.Api.CopyTestAsync(teacher, shared);
        Assert.NotEqual(shared, copy.Id);
        Assert.False(copy.IsPublished);
        Assert.False(copy.IsSharedTemplate);
        Assert.Equal(10, copy.Questions.Count);
        Assert.EndsWith($"({ExamApi.CopySuffix})", copy.Title);
        var lvCopy = await env.Api.CopyTestAsync(teacher, shared, " kopija ");
        Assert.EndsWith("(kopija)", lvCopy.Title);
        await env.Api.DeleteTestAsync(teacher, lvCopy.Id);

        // The copy belongs to the teacher and changing it does not touch the original.
        copy.Questions.RemoveAt(0);
        await env.Api.SaveTestAsync(teacher, copy);
        var admin = await env.LoginAsync("testadmin");
        Assert.Equal(10, (await env.Api.GetTestAsync(admin, shared)).Questions.Count);
        Assert.Equal(9, (await env.Api.GetTestAsync(teacher, copy.Id)).Questions.Count);

        // Sharing own test makes it visible as template; another teacher can copy it.
        var own = await env.Api.SaveTestAsync(teacher, new TestDetailDto { Title = "Mine", IsSharedTemplate = true });
        var sysAdmin = await env.LoginAsync("admin");
        var colleague = await env.Api.SaveUserAsync(sysAdmin, new UserSaveRequest
        {
            Username = "teacher2", FullName = "Second Teacher", Role = Core.Domain.UserRole.Teacher, NewPassword = "Teach#Second2026"
        });
        var login = await env.Api.LoginAsync(default, new LoginRequest { Username = "teacher2", Password = "Teach#Second2026" });
        var t2 = new CallContext(login.Session!.Token, "t");
        Assert.Contains(await env.Api.GetTestsAsync(t2), t => t.Id == own.Id && t.IsSharedTemplate && !t.CanEdit);
        Assert.Equal("Mine (copy)", (await env.Api.CopyTestAsync(t2, own.Id)).Title);
        Assert.True(colleague.Id > 0);
    }

    [Fact]
    public async Task Version_1_database_is_upgraded_in_place()
    {
        await using var env = await TestEnv.CreateAsync();
        await using (var db = await env.Factory.CreateDbContextAsync())
        {
            // Simulate a 1.0 database: column missing, schema version 1.
            await db.Database.ExecuteSqlRawAsync("ALTER TABLE \"Tests\" DROP COLUMN \"IsSharedTemplate\"");
            await db.Database.ExecuteSqlRawAsync("UPDATE \"Settings\" SET \"Value\" = '1' WHERE \"Key\" = 'Schema.Version'");
        }
        await DatabaseInitializer.InitializeAsync(env.Factory);

        await using var check = await env.Factory.CreateDbContextAsync();
        Assert.Equal(ExamDbContext.SchemaVersion.ToString(), (await check.Settings.SingleAsync(s => s.Key == "Schema.Version")).Value);
        Assert.Equal(3, await check.Tests.CountAsync(t => !t.IsSharedTemplate)); // data kept, new column defaults to false
        Assert.NotEmpty(await env.Api.GetTestsAsync(await env.LoginAsync("teacher")));
    }
}
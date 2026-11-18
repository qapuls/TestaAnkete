using ClosedXML.Excel;
using ExamDesk.Core.Contracts;
using ExamDesk.Core.Domain;
using ExamDesk.Core.Excel;
using ExamDesk.Core.Security;
using ExamDesk.Data;

namespace ExamDesk.Tests;

public class UserImportTests
{
    [Fact]
    public void Usernames_roles_and_temporary_passwords()
    {
        Assert.Equal("janis.berzins", UserListExcel.UsernameFromName("Jānis Bērziņš"));
        Assert.Equal("ivan.petrov", UserListExcel.UsernameFromName("Иван Петров"));
        Assert.Equal(UserRole.Teacher, UserListExcel.ParseRole("Skolotājs"));
        Assert.Equal(UserRole.Teacher, UserListExcel.ParseRole("учитель"));
        Assert.Equal(UserRole.TestAdministrator, UserListExcel.ParseRole("Test administrator"));
        Assert.Equal(UserRole.SystemAdministrator, UserListExcel.ParseRole("Sistēmas administrators"));
        Assert.Equal(UserRole.Student, UserListExcel.ParseRole(""));
        Assert.Null(UserListExcel.ParseRole("director"));
        for (var i = 0; i < 50; i++) Assert.True(PasswordPolicy.IsValid(Tokens.NewTemporaryPassword()));
    }

    [Fact]
    public async Task Administrator_imports_a_class_from_excel()
    {
        // The list a school would fill in (template from the program).
        using var wb = new XLWorkbook(new MemoryStream(UserListExcel.CreateTemplate()));
        var ws = wb.Worksheet("Users");
        ws.Cell(5, 1).Value = "Jānis Bērziņš";   // same name as row 2 -> janis.berzins2
        ws.Cell(6, 1).Value = "Nobody";
        ws.Cell(6, 3).Value = "director";        // unknown role -> reported, not imported
        using var ms = new MemoryStream();
        wb.SaveAs(ms);
        ms.Position = 0;
        var rows = UserListExcel.Parse(ms, out var errors);
        Assert.Equal(4, rows.Count);
        Assert.Equal((6, "Users.Import.BadRole"), Assert.Single(errors));

        await using var env = await TestEnv.CreateAsync();
        var teacher = await env.LoginAsync("teacher");
        Assert.Equal(ApiErrorCode.Forbidden, (await Assert.ThrowsAsync<ApiException>(() => env.Api.ImportUsersAsync(teacher, rows))).Code);

        var admin = await env.LoginAsync("admin");
        var results = await env.Api.ImportUsersAsync(admin, rows);
        Assert.All(results, r => Assert.Null(r.Error));
        Assert.Equal(new[] { "janis.berzins", "anna.kalnina", "p.ozols", "janis.berzins2" }, results.Select(r => r.Username));
        Assert.Equal(UserRole.Teacher, results[2].Role);

        // Importing the same explicit username again is refused for that row only.
        var again = await env.Api.ImportUsersAsync(admin, new List<UserImportRow> { new() { RowNumber = 2, FullName = "Pēteris Ozols", Username = "p.ozols", Role = UserRole.Teacher } });
        Assert.Equal("Users.Import.UsernameTaken", Assert.Single(again).Error);

        // The new student signs in with the temporary password and must change it first.
        var login = await env.Api.LoginAsync(new CallContext(null, "test"), new LoginRequest { Username = "janis.berzins", Password = results[0].TemporaryPassword! });
        Assert.Equal(LoginStatus.Success, login.Status);
        Assert.True(login.Session!.MustChangePassword);

        var credentials = UserListExcel.CreateCredentials(results, k => k);
        Assert.True(credentials.Length > 1000);
    }
}

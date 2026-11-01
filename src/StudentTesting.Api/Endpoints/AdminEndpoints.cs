using System.Security.Claims;
using System.Text;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using StudentTesting.Api.Contracts;
using StudentTesting.Api.Data;
using StudentTesting.Api.Domain;

namespace StudentTesting.Api.Endpoints;

public static class AdminEndpoints
{
    private static readonly string[] ResultRoles = [Roles.SystemAdministrator, Roles.TestAdministrator, Roles.Teacher];

    public static IEndpointRouteBuilder MapAdminEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/admin").WithTags("Administration")
            .RequireAuthorization(policy => policy.RequireRole(ResultRoles));

        group.MapGet("/results", async (
            Guid? quizId,
            Guid? studentId,
            DateTimeOffset? fromUtc,
            DateTimeOffset? toUtc,
            TestingDbContext db,
            CancellationToken cancellationToken) =>
        {
            var query = db.Attempts.Where(attempt => attempt.SubmittedAtUtc != null);
            if (quizId is not null)
                query = query.Where(attempt => attempt.QuizId == quizId);
            if (studentId is not null)
                query = query.Where(attempt => attempt.UserId == studentId);
            if (fromUtc is not null)
                query = query.Where(attempt => attempt.SubmittedAtUtc >= fromUtc);
            if (toUtc is not null)
                query = query.Where(attempt => attempt.SubmittedAtUtc <= toUtc);

            var rows = await query
                .OrderByDescending(attempt => attempt.SubmittedAtUtc)
                .Take(5000)
                .Join(db.Users, attempt => attempt.UserId, user => user.Id, (attempt, user) => new
                {
                    attempt.Id,
                    attempt.QuizId,
                    StudentName = user.DisplayName,
                    user.Email,
                    user.StudentId,
                    attempt.StartedAtUtc,
                    attempt.SubmittedAtUtc,
                    attempt.Score,
                    attempt.QuestionCount
                })
                .ToListAsync(cancellationToken);

            return Results.Ok(rows);
        });

        group.MapGet("/results/export.csv", async (
            Guid? quizId,
            Guid? studentId,
            DateTimeOffset? fromUtc,
            DateTimeOffset? toUtc,
            TestingDbContext db,
            CancellationToken cancellationToken) =>
        {
            var query = db.Attempts.Where(attempt => attempt.SubmittedAtUtc != null);
            if (quizId is not null)
                query = query.Where(attempt => attempt.QuizId == quizId);
            if (studentId is not null)
                query = query.Where(attempt => attempt.UserId == studentId);
            if (fromUtc is not null)
                query = query.Where(attempt => attempt.SubmittedAtUtc >= fromUtc);
            if (toUtc is not null)
                query = query.Where(attempt => attempt.SubmittedAtUtc <= toUtc);

            var rows = await query
                .OrderByDescending(attempt => attempt.SubmittedAtUtc)
                .Take(5000)
                .Join(db.Users, attempt => attempt.UserId, user => user.Id, (attempt, user) => new
                {
                    attempt.Id,
                    attempt.QuizId,
                    StudentName = user.DisplayName,
                    user.Email,
                    user.StudentId,
                    attempt.StartedAtUtc,
                    attempt.SubmittedAtUtc,
                    attempt.Score,
                    attempt.QuestionCount
                })
                .ToListAsync(cancellationToken);

            var csv = new StringBuilder("AttemptId,QuizId,StudentName,Email,StudentId,StartedAtUtc,SubmittedAtUtc,Score,QuestionCount\r\n");
            foreach (var row in rows)
            {
                csv.AppendLine(string.Join(',', new[]
                {
                    Csv(row.Id.ToString()),
                    Csv(row.QuizId.ToString()),
                    Csv(row.StudentName),
                    Csv(row.Email),
                    Csv(row.StudentId ?? ""),
                    Csv(row.StartedAtUtc.ToString("O")),
                    Csv(row.SubmittedAtUtc?.ToString("O") ?? ""),
                    Csv(row.Score?.ToString() ?? ""),
                    Csv(row.QuestionCount.ToString())
                }));
            }

            return Results.File(Encoding.UTF8.GetBytes(csv.ToString()), "text/csv; charset=utf-8", "test-results.csv");
        });

        group.MapGet("/results/export.xlsx", async (
            Guid? quizId,
            Guid? studentId,
            DateTimeOffset? fromUtc,
            DateTimeOffset? toUtc,
            TestingDbContext db,
            CancellationToken cancellationToken) =>
        {
            var query = db.Attempts.Where(attempt => attempt.SubmittedAtUtc != null);
            if (quizId is not null)
                query = query.Where(attempt => attempt.QuizId == quizId);
            if (studentId is not null)
                query = query.Where(attempt => attempt.UserId == studentId);
            if (fromUtc is not null)
                query = query.Where(attempt => attempt.SubmittedAtUtc >= fromUtc);
            if (toUtc is not null)
                query = query.Where(attempt => attempt.SubmittedAtUtc <= toUtc);

            var rows = await query
                .OrderByDescending(attempt => attempt.SubmittedAtUtc)
                .Take(5000)
                .Join(db.Users, attempt => attempt.UserId, user => user.Id, (attempt, user) => new
                {
                    attempt.Id,
                    attempt.QuizId,
                    StudentName = user.DisplayName,
                    user.Email,
                    user.StudentId,
                    attempt.StartedAtUtc,
                    attempt.SubmittedAtUtc,
                    attempt.Score,
                    attempt.QuestionCount
                })
                .ToListAsync(cancellationToken);

            using var workbook = new XLWorkbook();
            var sheet = workbook.Worksheets.Add("Results");
            var headers = new[] { "AttemptId", "QuizId", "StudentName", "Email", "StudentId", "StartedAtUtc", "SubmittedAtUtc", "Score", "QuestionCount" };
            for (var column = 0; column < headers.Length; column++)
                sheet.Cell(1, column + 1).Value = headers[column];
            for (var index = 0; index < rows.Count; index++)
            {
                var row = rows[index];
                var excelRow = index + 2;
                sheet.Cell(excelRow, 1).Value = row.Id.ToString();
                sheet.Cell(excelRow, 2).Value = row.QuizId.ToString();
                sheet.Cell(excelRow, 3).Value = row.StudentName;
                sheet.Cell(excelRow, 4).Value = row.Email;
                sheet.Cell(excelRow, 5).Value = row.StudentId ?? string.Empty;
                sheet.Cell(excelRow, 6).Value = row.StartedAtUtc.ToString("O");
                sheet.Cell(excelRow, 7).Value = row.SubmittedAtUtc?.ToString("O") ?? string.Empty;
                sheet.Cell(excelRow, 8).Value = row.Score ?? 0;
                sheet.Cell(excelRow, 9).Value = row.QuestionCount;
            }
            sheet.Columns().AdjustToContents();
            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return Results.File(stream.ToArray(), "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "test-results.xlsx");
        });

        group.MapGet("/audit", async (
            DateTimeOffset? fromUtc,
            TestingDbContext db,
            CancellationToken cancellationToken) =>
        {
            var cutoff = fromUtc ?? DateTimeOffset.UtcNow.AddDays(-30);
            var events = await db.AuditEvents
                .Where(item => item.OccurredAtUtc >= cutoff)
                .OrderByDescending(item => item.OccurredAtUtc)
                .Take(5000)
                .ToListAsync(cancellationToken);
            return Results.Ok(events);
        }).RequireAuthorization(policy => policy.RequireRole(Roles.SystemAdministrator));

        return endpoints;
    }

    private static string Csv(string value)
    {
        var safeValue = value.Length > 0 && value[0] is '=' or '+' or '-' or '@' or '\t' or '\r'
            ? $"'{value}"
            : value;
        return $"\"{safeValue.Replace("\"", "\"\"")}\"";
    }
}

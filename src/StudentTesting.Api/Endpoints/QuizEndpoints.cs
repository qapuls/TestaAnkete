using System.Security.Claims;
using System.IO.Compression;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using StudentTesting.Api.Contracts;
using StudentTesting.Api.Data;
using StudentTesting.Api.Domain;
using StudentTesting.Api.Security;

namespace StudentTesting.Api.Endpoints;

public static class QuizEndpoints
{
    private static readonly string[] EditorRoles = [Roles.SystemAdministrator, Roles.TestAdministrator];

    public static IEndpointRouteBuilder MapQuizEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/quizzes").WithTags("Quizzes").RequireAuthorization();

        group.MapGet("/", async (TestingDbContext db, ClaimsPrincipal principal, CancellationToken cancellationToken) =>
        {
            var userId = AuthEndpoints.GetUserId(principal);
            if (userId is null)
                return Results.Unauthorized();
            return Results.Ok(await db.Quizzes
                .Where(quiz => quiz.IsActive)
                .Where(quiz => !quiz.RequiresInvitation ||
                    quiz.Invitations.Any(invite => invite.RedeemedByUserId == userId))
                .OrderBy(quiz => quiz.Title)
                .Select(quiz => new QuizSummary(quiz.Id, quiz.Title, quiz.DurationMinutes, quiz.Questions.Count, quiz.MaxAttempts, quiz.RequiresInvitation))
                .ToListAsync(cancellationToken));
        })
            .RequireAuthorization(policy => policy.RequireRole(Roles.Student));

        group.MapGet("/manage", async (TestingDbContext db, CancellationToken cancellationToken) =>
            Results.Ok(await db.Quizzes
                .OrderBy(quiz => quiz.Title)
                .Select(quiz => new QuizSummary(quiz.Id, quiz.Title, quiz.DurationMinutes, quiz.Questions.Count, quiz.MaxAttempts, quiz.RequiresInvitation))
                .ToListAsync(cancellationToken)))
            .RequireAuthorization(policy => policy.RequireRole(EditorRoles));

        group.MapPost("/", async (
            CreateQuizRequest request,
            TestingDbContext db,
            AuditWriter audit,
            ClaimsPrincipal principal,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Title) || request.DurationMinutes is < 1 or > 600 || request.MaxAttempts is < 1 or > 100)
                return Results.BadRequest(new ApiError("Provide a title, duration from 1 to 600 minutes, and between 1 and 100 attempts."));

            var quiz = new Quiz
            {
                Title = request.Title.Trim(),
                DurationMinutes = request.DurationMinutes,
                MaxAttempts = request.MaxAttempts,
                RequiresInvitation = request.RequiresInvitation
            };
            db.Quizzes.Add(quiz);
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(AuthEndpoints.GetUserId(principal), "QuizCreated", quiz.Id.ToString(), cancellationToken);
            return Results.Created($"/api/quizzes/{quiz.Id}", new QuizSummary(quiz.Id, quiz.Title, quiz.DurationMinutes, 0, quiz.MaxAttempts, quiz.RequiresInvitation));
        }).RequireAuthorization(policy => policy.RequireRole(EditorRoles));

        group.MapPost("/{quizId:guid}/import", async (
            Guid quizId,
            IFormFile file,
            TestingDbContext db,
            AuditWriter audit,
            ClaimsPrincipal principal,
            CancellationToken cancellationToken) =>
        {
            if (file is null || file.Length is 0 or > 10_000_000)
                return Results.BadRequest(new ApiError("Upload an Excel file no larger than 10 MB."));
            if (!Path.GetExtension(file.FileName).Equals(".xlsx", StringComparison.OrdinalIgnoreCase))
                return Results.BadRequest(new ApiError("Only .xlsx files are supported."));

            var quiz = await db.Quizzes.Include(item => item.Questions)
                .SingleOrDefaultAsync(item => item.Id == quizId, cancellationToken);
            if (quiz is null)
                return Results.NotFound(new ApiError("Test not found."));

            using var stream = file.OpenReadStream();
            try
            {
                using var archive = new ZipArchive(stream, ZipArchiveMode.Read, leaveOpen: true);
                if (archive.Entries.Count > 500 || archive.Entries.Sum(entry => entry.Length) > 50_000_000)
                    return Results.BadRequest(new ApiError("The Excel workbook contains too much compressed data."));
            }
            catch (InvalidDataException)
            {
                return Results.BadRequest(new ApiError("The uploaded file is not a valid Excel workbook."));
            }
            stream.Position = 0;
            using var workbook = new XLWorkbook(stream);
            var sheet = workbook.Worksheets.FirstOrDefault(item =>
                item.Name.Equals("Questions", StringComparison.OrdinalIgnoreCase));
            if (sheet is null)
                return Results.BadRequest(new ApiError("The workbook must contain a 'Questions' worksheet."));

            var imported = new List<Question>();
            var lastRow = sheet.LastRowUsed()?.RowNumber() ?? 1;
            for (var rowNumber = 2; rowNumber <= lastRow; rowNumber++)
            {
                var row = sheet.Row(rowNumber);
                var text = row.Cell(1).GetString().Trim();
                var options = Enumerable.Range(2, 4).Select(column => row.Cell(column).GetString().Trim()).ToArray();
                var correctOption = row.Cell(6).GetString().Trim().ToUpperInvariant();

                if (string.IsNullOrWhiteSpace(text) || options.Any(string.IsNullOrWhiteSpace) || correctOption is not ("A" or "B" or "C" or "D"))
                    return Results.BadRequest(new ApiError($"Invalid question data in row {rowNumber}. Expected question, four answers, and correct option A-D."));

                imported.Add(new Question
                {
                    QuizId = quiz.Id,
                    Text = text,
                    OptionA = options[0],
                    OptionB = options[1],
                    OptionC = options[2],
                    OptionD = options[3],
                    CorrectOption = correctOption
                });
                if (imported.Count > 200)
                    return Results.BadRequest(new ApiError("A test may contain no more than 200 questions."));
            }

            if (imported.Count == 0)
                return Results.BadRequest(new ApiError("The worksheet contains no questions."));

            await using var transaction = await db.Database.BeginTransactionAsync(cancellationToken);
            db.Questions.RemoveRange(quiz.Questions);
            db.Questions.AddRange(imported);
            await db.SaveChangesAsync(cancellationToken);
            await transaction.CommitAsync(cancellationToken);
            await audit.WriteAsync(AuthEndpoints.GetUserId(principal), "QuizImported", $"{quiz.Id}; questions={imported.Count}", cancellationToken);
            return Results.Ok(new { quiz.Id, ImportedQuestions = imported.Count });
        })
            .RequireAuthorization(policy => policy.RequireRole(EditorRoles))
            .DisableAntiforgery();

        group.MapPut("/{quizId:guid}", async (
            Guid quizId,
            CreateQuizRequest request,
            TestingDbContext db,
            AuditWriter audit,
            ClaimsPrincipal principal,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Title) || request.DurationMinutes is < 1 or > 600 || request.MaxAttempts is < 1 or > 100)
                return Results.BadRequest(new ApiError("Invalid test settings."));

            var quiz = await db.Quizzes.FindAsync([quizId], cancellationToken);
            if (quiz is null)
                return Results.NotFound(new ApiError("Test not found."));

            quiz.Title = request.Title.Trim();
            quiz.DurationMinutes = request.DurationMinutes;
            quiz.MaxAttempts = request.MaxAttempts;
            quiz.RequiresInvitation = request.RequiresInvitation;
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(AuthEndpoints.GetUserId(principal), "QuizUpdated", quiz.Id.ToString(), cancellationToken);
            return Results.NoContent();
        }).RequireAuthorization(policy => policy.RequireRole(EditorRoles));

        group.MapDelete("/{quizId:guid}", async (
            Guid quizId,
            TestingDbContext db,
            AuditWriter audit,
            ClaimsPrincipal principal,
            CancellationToken cancellationToken) =>
        {
            var quiz = await db.Quizzes.FindAsync([quizId], cancellationToken);
            if (quiz is null)
                return Results.NotFound(new ApiError("Test not found."));

            quiz.IsActive = false;
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(AuthEndpoints.GetUserId(principal), "QuizDeactivated", quiz.Id.ToString(), cancellationToken);
            return Results.NoContent();
        }).RequireAuthorization(policy => policy.RequireRole(EditorRoles));

        return endpoints;
    }
}

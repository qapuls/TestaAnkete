using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using Npgsql;
using StudentTesting.Api.Contracts;
using StudentTesting.Api.Data;
using StudentTesting.Api.Domain;
using StudentTesting.Api.Security;

namespace StudentTesting.Api.Endpoints;

public static class AttemptEndpoints
{
    public static IEndpointRouteBuilder MapAttemptEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/attempts").WithTags("Test attempts").RequireAuthorization();

        group.MapGet("/mine", async (
            TestingDbContext db,
            ClaimsPrincipal principal,
            CancellationToken cancellationToken) =>
        {
            var userId = AuthEndpoints.GetUserId(principal);
            var results = await db.Attempts
                .Where(item => item.UserId == userId && item.SubmittedAtUtc != null)
                .OrderByDescending(item => item.SubmittedAtUtc)
                .Join(db.Quizzes, attempt => attempt.QuizId, quiz => quiz.Id, (attempt, quiz) =>
                    new AttemptSummary(attempt.Id, quiz.Id, quiz.Title, attempt.StartedAtUtc, attempt.SubmittedAtUtc!.Value, attempt.Score ?? 0, attempt.QuestionCount))
                .ToListAsync(cancellationToken);
            return Results.Ok(results);
        }).RequireAuthorization(policy => policy.RequireRole(Roles.Student));

        group.MapPost("/{quizId:guid}/start", async (
            Guid quizId,
            TestingDbContext db,
            AuditWriter audit,
            ClaimsPrincipal principal,
            CancellationToken cancellationToken) =>
        {
            var userId = AuthEndpoints.GetUserId(principal);
            if (userId is null)
                return Results.Unauthorized();

            var quiz = await db.Quizzes.Include(item => item.Questions)
                .SingleOrDefaultAsync(item => item.Id == quizId && item.IsActive, cancellationToken);
            if (quiz is null || quiz.Questions.Count == 0)
                return Results.NotFound(new ApiError("Available test not found."));

            if (quiz.RequiresInvitation && !await db.QuizInvites.AnyAsync(
                invite => invite.QuizId == quiz.Id && invite.RedeemedByUserId == userId,
                cancellationToken))
                return Results.Forbid();

            var now = DateTimeOffset.UtcNow;
            var activeAttempt = await db.Attempts.AnyAsync(
                item => item.UserId == userId && item.SubmittedAtUtc == null && item.EndsAtUtc > now,
                cancellationToken);
            if (activeAttempt)
                return Results.Conflict(new ApiError("You already have an active test attempt."));

            await FinalizeExpiredAttemptsAsync(db, userId.Value, now, cancellationToken);

            var completedAttempts = await db.Attempts.CountAsync(
                item => item.UserId == userId && item.QuizId == quizId && item.SubmittedAtUtc != null,
                cancellationToken);
            if (completedAttempts >= quiz.MaxAttempts)
                return Results.Conflict(new ApiError("The maximum number of attempts has been reached."));

            var attempt = new TestAttempt
            {
                QuizId = quiz.Id,
                UserId = userId.Value,
                StartedAtUtc = now,
                EndsAtUtc = now.AddMinutes(quiz.DurationMinutes),
                QuestionCount = quiz.Questions.Count,
                Answers = quiz.Questions.Select(question => new AttemptAnswer
                {
                    QuestionId = question.Id,
                    SnapshotQuestionText = question.Text,
                    SnapshotOptionA = question.OptionA,
                    SnapshotOptionB = question.OptionB,
                    SnapshotOptionC = question.OptionC,
                    SnapshotOptionD = question.OptionD,
                    SnapshotCorrectOption = question.CorrectOption
                }).ToList()
            };

            db.Attempts.Add(attempt);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return Results.Conflict(new ApiError("You already have an active test attempt."));
            }

            await audit.WriteAsync(userId, "AttemptStarted", attempt.Id.ToString(), cancellationToken);
            var questions = attempt.Answers
                .Select(answer => new QuizQuestion(answer.QuestionId, answer.SnapshotQuestionText, answer.SnapshotOptionA, answer.SnapshotOptionB, answer.SnapshotOptionC, answer.SnapshotOptionD))
                .ToArray();
            return Results.Ok(new AttemptStarted(attempt.Id, quiz.Title, attempt.StartedAtUtc, attempt.EndsAtUtc, questions));
        }).RequireAuthorization(policy => policy.RequireRole(Roles.Student));

        group.MapGet("/active", async (
            TestingDbContext db,
            ClaimsPrincipal principal,
            CancellationToken cancellationToken) =>
        {
            var userId = AuthEndpoints.GetUserId(principal);
            if (userId is null)
                return Results.Unauthorized();
            await FinalizeExpiredAttemptsAsync(db, userId.Value, DateTimeOffset.UtcNow, cancellationToken);
            var attempt = await db.Attempts
                .Include(item => item.Answers)
                .Where(item => item.UserId == userId && item.SubmittedAtUtc == null && item.EndsAtUtc > DateTimeOffset.UtcNow)
                .OrderByDescending(item => item.StartedAtUtc)
                .FirstOrDefaultAsync(cancellationToken);
            if (attempt is null)
                return Results.NoContent();

            var quiz = await db.Quizzes.FindAsync([attempt.QuizId], cancellationToken);
            var questions = attempt.Answers
                .Select(answer => new AttemptQuestion(
                    answer.QuestionId,
                    answer.SnapshotQuestionText,
                    answer.SnapshotOptionA,
                    answer.SnapshotOptionB,
                    answer.SnapshotOptionC,
                    answer.SnapshotOptionD,
                    answer.SelectedOption))
                .ToArray();

            return Results.Ok(new AttemptInProgress(
                attempt.Id,
                quiz?.Title ?? "Test",
                attempt.StartedAtUtc,
                attempt.EndsAtUtc,
                questions));
        }).RequireAuthorization(policy => policy.RequireRole(Roles.Student));

        group.MapPut("/{attemptId:guid}/answers", async (
            Guid attemptId,
            SubmitAttemptRequest request,
            TestingDbContext db,
            ClaimsPrincipal principal,
            CancellationToken cancellationToken) =>
        {
            var userId = AuthEndpoints.GetUserId(principal);
            var attempt = await db.Attempts
                .Include(item => item.Answers)
                .SingleOrDefaultAsync(item => item.Id == attemptId && item.UserId == userId, cancellationToken);
            if (attempt is null)
                return Results.NotFound(new ApiError("Attempt not found."));
            if (request.Answers is null)
                return Results.BadRequest(new ApiError("Answers are required."));
            if (attempt.SubmittedAtUtc is not null || attempt.EndsAtUtc <= DateTimeOffset.UtcNow)
                return Results.Conflict(new ApiError("This attempt is no longer active."));

            if (request.Answers.Keys.Any(questionId => attempt.Answers.All(answer => answer.QuestionId != questionId)))
                return Results.BadRequest(new ApiError("The answers contain a question outside this test."));
            if (request.Answers.Values.Any(value => value is not null && value.ToUpperInvariant() is not ("A" or "B" or "C" or "D")))
                return Results.BadRequest(new ApiError("Answers must be A, B, C, D, or null."));

            foreach (var (questionId, answer) in request.Answers)
            {
                var existing = attempt.Answers.Single(item => item.QuestionId == questionId);
                var selected = string.IsNullOrWhiteSpace(answer) ? null : answer.Trim().ToUpperInvariant();
                existing.SelectedOption = selected;
            }

            await db.SaveChangesAsync(cancellationToken);
            return Results.NoContent();
        }).RequireAuthorization(policy => policy.RequireRole(Roles.Student));

        group.MapPost("/{attemptId:guid}/submit", async (
            Guid attemptId,
            SubmitAttemptRequest request,
            TestingDbContext db,
            AuditWriter audit,
            ClaimsPrincipal principal,
            CancellationToken cancellationToken) =>
        {
            var userId = AuthEndpoints.GetUserId(principal);
            var attempt = await db.Attempts
                .Include(item => item.Answers)
                .Include(item => item.Answers)
                .SingleOrDefaultAsync(item => item.Id == attemptId && item.UserId == userId, cancellationToken);
            if (attempt is null)
                return Results.NotFound(new ApiError("Attempt not found."));
            if (attempt.SubmittedAtUtc is not null)
                return Results.Conflict(new ApiError("This attempt has already been submitted."));
            if (request.Answers is null)
                return Results.BadRequest(new ApiError("Answers are required."));

            if (request.Answers.Keys.Any(questionId => attempt.Answers.All(answer => answer.QuestionId != questionId)))
                return Results.BadRequest(new ApiError("The submission contains a question outside this test."));
            if (request.Answers.Values.Any(value => value is not null && value.ToUpperInvariant() is not ("A" or "B" or "C" or "D")))
                return Results.BadRequest(new ApiError("Answers must be A, B, C, D, or null."));

            var now = DateTimeOffset.UtcNow;
            var timedOut = now >= attempt.EndsAtUtc;
            var answers = timedOut
                ? attempt.Answers.ToDictionary(answer => answer.QuestionId, answer => answer.SelectedOption)
                : request.Answers.ToDictionary(
                    pair => pair.Key,
                    pair => string.IsNullOrWhiteSpace(pair.Value) ? null : pair.Value.Trim().ToUpperInvariant());

            foreach (var answer in attempt.Answers)
            {
                answer.SelectedOption = answers.GetValueOrDefault(answer.QuestionId);
            }

            attempt.Score = ScoreCalculator.CountCorrect(attempt.Answers);
            attempt.SubmittedAtUtc = now;
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(userId, timedOut ? "AttemptTimedOut" : "AttemptSubmitted", $"{attempt.Id}; score={attempt.Score}/{attempt.QuestionCount}", cancellationToken);

            return Results.Ok(new { attempt.Id, Score = attempt.Score, attempt.QuestionCount, attempt.SubmittedAtUtc });
        }).RequireAuthorization(policy => policy.RequireRole(Roles.Student));

        group.MapGet("/{attemptId:guid}/result", async (
            Guid attemptId,
            TestingDbContext db,
            ClaimsPrincipal principal,
            CancellationToken cancellationToken) =>
        {
            var query = db.Attempts
                .Where(item => item.Id == attemptId && item.SubmittedAtUtc != null);

            if (principal.IsInRole(Roles.Student))
            {
                var userId = AuthEndpoints.GetUserId(principal);
                query = query.Where(item => item.UserId == userId);
            }
            else if (!principal.IsInRole(Roles.SystemAdministrator) &&
                     !principal.IsInRole(Roles.TestAdministrator) &&
                     !principal.IsInRole(Roles.Teacher))
            {
                return Results.Forbid();
            }

            var attempt = await query
                .Include(item => item.Answers)
                .SingleOrDefaultAsync(cancellationToken);
            if (attempt is null)
                return Results.NotFound(new ApiError("Submitted result not found."));

            var quiz = await db.Quizzes.FindAsync([attempt.QuizId], cancellationToken);
            var user = await db.Users.FindAsync([attempt.UserId], cancellationToken);
            var review = attempt.Answers
                .Select(answer =>
                {
                    return new QuestionReview(
                        answer.QuestionId,
                        answer.SnapshotQuestionText,
                        FormatOption(answer, answer.SelectedOption),
                        FormatOption(answer, answer.SnapshotCorrectOption)!,
                        answer.SelectedOption == answer.SnapshotCorrectOption);
                })
                .ToArray();

            return Results.Ok(new AttemptResult(
                attempt.Id,
                attempt.QuizId,
                quiz?.Title ?? "Test",
                user?.DisplayName ?? "Student",
                attempt.StartedAtUtc,
                attempt.SubmittedAtUtc!.Value,
                attempt.Score ?? 0,
                attempt.QuestionCount,
                review));
        });

        return endpoints;
    }

    private static async Task FinalizeExpiredAttemptsAsync(
        TestingDbContext db,
        Guid userId,
        DateTimeOffset now,
        CancellationToken cancellationToken)
    {
        var expiredAttempts = await db.Attempts
            .Include(item => item.Answers)
            .Where(item => item.UserId == userId && item.SubmittedAtUtc == null && item.EndsAtUtc <= now)
            .ToListAsync(cancellationToken);
        foreach (var expired in expiredAttempts)
        {
            expired.Score = ScoreCalculator.CountCorrect(expired.Answers);
            expired.SubmittedAtUtc = expired.EndsAtUtc;
            db.AuditEvents.Add(new AuditEvent
            {
                UserId = userId,
                EventType = "AttemptTimedOut",
                Details = expired.Id.ToString(),
                OccurredAtUtc = expired.EndsAtUtc
            });
        }
        if (expiredAttempts.Count > 0)
            await db.SaveChangesAsync(cancellationToken);
    }

    private static string? FormatOption(AttemptAnswer answer, string? option) => option switch
    {
        "A" => answer.SnapshotOptionA,
        "B" => answer.SnapshotOptionB,
        "C" => answer.SnapshotOptionC,
        "D" => answer.SnapshotOptionD,
        _ => null
    };
}

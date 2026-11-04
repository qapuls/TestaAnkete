using ExamDesk.Core.Contracts;
using ExamDesk.Core.Domain;
using ExamDesk.Core.Qr;
using ExamDesk.Core.Scoring;
using ExamDesk.Core.Security;
using Microsoft.EntityFrameworkCore;

namespace ExamDesk.Data;

public sealed partial class ExamApi
{
    private static bool IsFinished(AttemptStatus s) => s is AttemptStatus.Submitted or AttemptStatus.TimedOut or AttemptStatus.Abandoned;

    private static bool IsOpenNow(Test t, DateTime now) =>
        t.IsPublished && !t.IsDeleted && (t.AvailableFrom is null || t.AvailableFrom <= now) && (t.AvailableUntil is null || t.AvailableUntil > now);

    public async Task<List<StudentTestDto>> GetAvailableTestsAsync(CallContext ctx)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx);
        await FinalizeExpiredAsync(db, user.Id);
        var now = Now;

        var activeTestId = await db.Attempts.Where(a => a.UserId == user.Id && a.Status == AttemptStatus.InProgress)
            .Select(a => (int?)a.TestId).FirstOrDefaultAsync();
        var tests = await db.Tests.AsNoTracking().Include(t => t.Category)
            .Where(t => !t.IsDeleted && t.IsPublished && (t.OpenToAllStudents || t.Id == activeTestId))
            .OrderBy(t => t.Title).ToListAsync();

        var result = new List<StudentTestDto>();
        foreach (var t in tests.Where(t => IsOpenNow(t, now) || t.Id == activeTestId))
            result.Add(await BuildStudentTestAsync(db, t, user.Id, now));
        return result;
    }

    private static async Task<StudentTestDto> BuildStudentTestAsync(ExamDbContext db, Test t, int userId, DateTime now)
    {
        var attempts = await db.Attempts.AsNoTracking().Where(a => a.TestId == t.Id && a.UserId == userId)
            .Select(a => new { a.Id, a.Status, a.ScorePercent }).ToListAsync();
        var finished = attempts.Where(a => a.Status != AttemptStatus.InProgress).ToList();
        var inProgress = attempts.FirstOrDefault(a => a.Status == AttemptStatus.InProgress);
        var questionCount = await db.Questions.CountAsync(q => q.TestId == t.Id);
        if (t.QuestionsPerAttempt > 0) questionCount = Math.Min(questionCount, t.QuestionsPerAttempt);
        return new StudentTestDto
        {
            TestId = t.Id,
            Title = t.Title,
            Description = t.Description,
            CategoryName = t.Category?.Name,
            QuestionCount = questionCount,
            TimeLimitMinutes = t.TimeLimitMinutes,
            PassThresholdPercent = t.PassThresholdPercent,
            AttemptsUsed = finished.Count,
            MaxAttempts = t.MaxAttempts,
            InProgressAttemptId = inProgress?.Id,
            BestPercent = finished.Count == 0 ? null : finished.Max(a => a.ScorePercent),
            AvailableUntil = t.AvailableUntil,
            CanStart = inProgress is not null || (IsOpenNow(t, now) && questionCount > 0 && (t.MaxAttempts == 0 || finished.Count < t.MaxAttempts))
        };
    }

    public async Task<StudentTestDto> RedeemAccessCodeAsync(CallContext ctx, string code)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx);
        var access = await ValidateAccessCodeAsync(db, user, code, ctx);
        var test = await db.Tests.AsNoTracking().Include(t => t.Category).FirstAsync(t => t.Id == access.TestId);
        var dto = await BuildStudentTestAsync(db, test, user.Id, Now);
        dto.AccessCode = access.Code;
        return dto;
    }

    /// <summary>Checks expiry, revocation, use limits and one-time use per student. Failures are logged as security events.</summary>
    private async Task<AccessCode> ValidateAccessCodeAsync(ExamDbContext db, User user, string? rawCode, CallContext ctx)
    {
        var code = Tokens.NormalizeAccessCode(QrCodeService.ExtractCode(rawCode));
        var access = code.Length == 0 ? null : await db.AccessCodes.Include(c => c.Test).FirstOrDefaultAsync(c => c.Code == code);

        ApiErrorCode? error = null;
        if (access is null || access.IsRevoked || access.Test is null || access.Test.IsDeleted) error = ApiErrorCode.AccessCodeInvalid;
        else if (access.ValidUntil <= Now) error = ApiErrorCode.AccessCodeExpired;
        else if (!IsOpenNow(access.Test, Now)) error = ApiErrorCode.TestNotAvailable;
        else
        {
            var redemption = await db.AccessCodeRedemptions.Where(r => r.AccessCodeId == access.Id && r.UserId == user.Id)
                .OrderByDescending(r => r.Id).FirstOrDefaultAsync();
            if (redemption is not null)
            {
                // Already used by this student: allowed only to resume the attempt it started.
                var stillRunning = redemption.AttemptId is { } aid &&
                                   await db.Attempts.AnyAsync(a => a.Id == aid && a.Status == AttemptStatus.InProgress);
                if (!stillRunning) error = ApiErrorCode.AccessCodeUsed;
            }
            else if (access.MaxUses > 0 && access.UsedCount >= access.MaxUses) error = ApiErrorCode.AccessCodeUsed;
        }

        if (error is not null)
        {
            Audit(db, AuditCategory.Security, "AccessCodeRejected", user, $"{error} ({(code.Length > 2 ? code[..2] : "")}…)", false, ctx);
            await db.SaveChangesAsync();
            throw new ApiException(error.Value);
        }
        return access!;
    }

    public async Task<AttemptSessionDto> StartAttemptAsync(CallContext ctx, StartAttemptRequest request)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx);
        if (user.Role != UserRole.Student) throw new ApiException(ApiErrorCode.Forbidden, "StudentsOnly");
        await FinalizeExpiredAsync(db, user.Id);
        var now = Now;

        var running = await db.Attempts.Include(a => a.Answers)
            .FirstOrDefaultAsync(a => a.UserId == user.Id && a.Status == AttemptStatus.InProgress);
        if (running is not null)
        {
            if (running.TestId == request.TestId) return ToSession(running, now); // resume after crash / restart
            throw new ApiException(ApiErrorCode.ActiveAttemptExists, running.TestTitle);
        }

        var test = await db.Tests.Include(t => t.Questions).ThenInclude(q => q.Options).AsSplitQuery()
            .FirstOrDefaultAsync(t => t.Id == request.TestId && !t.IsDeleted) ?? throw new ApiException(ApiErrorCode.NotFound);
        if (!IsOpenNow(test, now) || test.Questions.Count == 0) throw new ApiException(ApiErrorCode.TestNotAvailable);

        AccessCode? access = null;
        if (!string.IsNullOrWhiteSpace(request.AccessCode))
        {
            access = await ValidateAccessCodeAsync(db, user, request.AccessCode, ctx);
            if (access.TestId != test.Id) throw new ApiException(ApiErrorCode.AccessCodeInvalid);
        }
        else if (!test.OpenToAllStudents) throw new ApiException(ApiErrorCode.AccessCodeInvalid);

        var finishedCount = await db.Attempts.CountAsync(a => a.TestId == test.Id && a.UserId == user.Id && a.Status != AttemptStatus.InProgress);
        if (test.MaxAttempts > 0 && finishedCount >= test.MaxAttempts) throw new ApiException(ApiErrorCode.AttemptLimitReached);

        var snapshot = BuildSnapshot(test);
        DateTime? deadline = test.TimeLimitMinutes > 0 ? now.AddMinutes(test.TimeLimitMinutes) : null;
        if (test.AvailableUntil is { } until && (deadline is null || until < deadline)) deadline = until;

        var attempt = new TestAttempt
        {
            TestId = test.Id,
            UserId = user.Id,
            TestVersion = test.Version,
            TestTitle = test.Title,
            StartedAt = now,
            Deadline = deadline,
            Status = AttemptStatus.InProgress,
            AllowNavigation = test.AllowNavigation,
            SnapshotJson = snapshot.ToJson(),
            TotalQuestions = snapshot.Questions.Count,
            PassThresholdPercent = test.PassThresholdPercent,
            AccessCodeId = access?.Id
        };
        db.Attempts.Add(attempt);
        Audit(db, AuditCategory.TestActivity, "AttemptStarted", user, $"Test #{test.Id} \"{test.Title}\" v{test.Version}", true, ctx);

        try { await db.SaveChangesAsync(); }
        catch (DbUpdateException)
        {
            // Unique index IX_Attempts_OneActivePerUser: a parallel request already started a test.
            throw new ApiException(ApiErrorCode.ActiveAttemptExists);
        }

        if (access is not null)
        {
            access.UsedCount++;
            db.AccessCodeRedemptions.Add(new AccessCodeRedemption { AccessCodeId = access.Id, UserId = user.Id, AttemptId = attempt.Id, RedeemedAt = now });
            await db.SaveChangesAsync();
        }
        return ToSession(attempt, now);
    }

    private static AttemptSnapshot BuildSnapshot(Test test)
    {
        var questions = test.Questions.OrderBy(q => q.OrderIndex).ToList();
        if (test.ShuffleQuestions || (test.QuestionsPerAttempt > 0 && test.QuestionsPerAttempt < questions.Count))
        {
            var shuffled = questions.ToArray();
            Random.Shared.Shuffle(shuffled);
            questions = shuffled.Take(test.QuestionsPerAttempt > 0 ? test.QuestionsPerAttempt : shuffled.Length).ToList();
            if (!test.ShuffleQuestions) questions = questions.OrderBy(q => q.OrderIndex).ToList();
        }

        var snapshot = new AttemptSnapshot();
        foreach (var q in questions)
        {
            var options = q.Options.OrderBy(o => o.OrderIndex).ToArray();
            if (test.ShuffleAnswers) Random.Shared.Shuffle(options);
            snapshot.Questions.Add(new SnapshotQuestion
            {
                QuestionId = q.Id,
                ExternalId = q.ExternalId,
                Text = q.Text,
                Category = q.Category,
                Explanation = q.Explanation,
                Options = options.Select(o => new SnapshotOption { Id = o.Id, Text = o.Text, IsCorrect = o.IsCorrect }).ToList()
            });
        }
        return snapshot;
    }

    /// <summary>What the student's client receives: no correct answers and no explanations.</summary>
    private static AttemptSessionDto ToSession(TestAttempt a, DateTime now)
    {
        var snapshot = AttemptSnapshot.FromJson(a.SnapshotJson);
        var answers = a.Answers.ToDictionary(x => x.QuestionId, x => ScoreCalculator.ParseIds(x.SelectedOptionIds));
        return new AttemptSessionDto
        {
            AttemptId = a.Id,
            TestId = a.TestId,
            TestTitle = a.TestTitle,
            StartedAt = a.StartedAt,
            Deadline = a.Deadline,
            ServerNow = now,
            AllowNavigation = a.AllowNavigation,
            Questions = snapshot.Questions.Select((q, i) => new AttemptQuestionDto
            {
                QuestionId = q.QuestionId,
                Index = i + 1,
                Text = q.Text,
                Category = q.Category,
                IsMultiple = q.IsMultiple,
                Options = q.Options.Select(o => new AttemptOptionDto { Id = o.Id, Text = o.Text }).ToList(),
                SelectedOptionIds = answers.TryGetValue(q.QuestionId, out var sel) ? sel.ToList() : new List<int>()
            }).ToList()
        };
    }

    public async Task<AttemptSessionDto?> GetActiveAttemptAsync(CallContext ctx)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx);
        await FinalizeExpiredAsync(db, user.Id);
        var attempt = await db.Attempts.Include(a => a.Answers)
            .FirstOrDefaultAsync(a => a.UserId == user.Id && a.Status == AttemptStatus.InProgress);
        return attempt is null ? null : ToSession(attempt, Now);
    }

    public async Task SaveAnswerAsync(CallContext ctx, int attemptId, SaveAnswerRequest request)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx);
        var attempt = await db.Attempts.Include(a => a.Answers).FirstOrDefaultAsync(a => a.Id == attemptId && a.UserId == user.Id)
                      ?? throw new ApiException(ApiErrorCode.NotFound);
        if (attempt.Status != AttemptStatus.InProgress) throw new ApiException(ApiErrorCode.AttemptClosed);

        var now = Now;
        if (attempt.Deadline is { } deadline && now > deadline + _options.AttemptGrace)
        {
            Finish(attempt, AttemptStatus.TimedOut, deadline);
            Audit(db, AuditCategory.TestActivity, "AttemptTimedOut", user, $"Attempt #{attempt.Id}", true, ctx);
            await db.SaveChangesAsync();
            throw new ApiException(ApiErrorCode.TimeExpired);
        }

        var question = AttemptSnapshot.FromJson(attempt.SnapshotJson).Questions.FirstOrDefault(q => q.QuestionId == request.QuestionId)
                       ?? throw Validation("Question");
        var selected = (request.SelectedOptionIds ?? Array.Empty<int>()).Distinct().ToArray();
        if (selected.Any(id => question.Options.All(o => o.Id != id))) throw Validation("Option");
        if (!question.IsMultiple && selected.Length > 1) throw Validation("SingleChoice");

        var answer = attempt.Answers.FirstOrDefault(a => a.QuestionId == request.QuestionId);
        if (answer is null)
        {
            answer = new AttemptAnswer { AttemptId = attempt.Id, QuestionId = request.QuestionId };
            attempt.Answers.Add(answer);
        }
        answer.SelectedOptionIds = ScoreCalculator.FormatIds(selected);
        answer.AnsweredAt = now;
        await db.SaveChangesAsync();
    }

    public async Task<AttemptResultDto> SubmitAttemptAsync(CallContext ctx, int attemptId)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx);
        var attempt = await db.Attempts.Include(a => a.Answers).Include(a => a.Test).Include(a => a.User)
                          .FirstOrDefaultAsync(a => a.Id == attemptId && a.UserId == user.Id)
                      ?? throw new ApiException(ApiErrorCode.NotFound);

        if (attempt.Status == AttemptStatus.InProgress)
        {
            var now = Now;
            var late = attempt.Deadline is { } d && now > d + _options.AttemptGrace;
            Finish(attempt, late ? AttemptStatus.TimedOut : AttemptStatus.Submitted, late ? attempt.Deadline!.Value : now);
            Audit(db, AuditCategory.TestActivity, late ? "AttemptTimedOut" : "AttemptSubmitted", user,
                $"Attempt #{attempt.Id}, test #{attempt.TestId}: {attempt.CorrectCount}/{attempt.TotalQuestions} ({attempt.ScorePercent}%)", true, ctx);
            await db.SaveChangesAsync();
        }
        // Submitting twice (e.g. retry after a network error) simply returns the stored result; answers can no longer change.
        return ToResult(attempt);
    }

    private static void Finish(TestAttempt attempt, AttemptStatus status, DateTime finishedAt)
    {
        var snapshot = AttemptSnapshot.FromJson(attempt.SnapshotJson);
        var answers = attempt.Answers.ToDictionary(a => a.QuestionId, a => ScoreCalculator.ParseIds(a.SelectedOptionIds));
        var score = ScoreCalculator.Calculate(snapshot, answers, attempt.PassThresholdPercent);
        attempt.Status = status;
        attempt.FinishedAt = finishedAt;
        attempt.CorrectCount = score.Correct;
        attempt.IncorrectCount = score.Incorrect;
        attempt.UnansweredCount = score.Unanswered;
        attempt.TotalQuestions = score.Total;
        attempt.ScorePercent = score.Percent;
        attempt.Passed = score.Passed;
    }

    /// <summary>Closes attempts whose deadline has passed (student closed the app, power loss…) using the answers saved so far.</summary>
    private async Task FinalizeExpiredAsync(ExamDbContext db, int? userId = null)
    {
        var limit = Now - _options.AttemptGrace;
        var q = db.Attempts.Include(a => a.Answers)
            .Where(a => a.Status == AttemptStatus.InProgress && a.Deadline != null && a.Deadline < limit);
        if (userId is not null) q = q.Where(a => a.UserId == userId);
        var expired = await q.ToListAsync();
        if (expired.Count == 0) return;
        foreach (var a in expired)
        {
            Finish(a, AttemptStatus.TimedOut, a.Deadline!.Value);
            db.AuditLog.Add(new AuditEntry
            {
                Timestamp = Now, Category = AuditCategory.TestActivity, Action = "AttemptTimedOut", UserId = a.UserId,
                Details = $"Attempt #{a.Id} closed automatically at deadline"
            });
        }
        await db.SaveChangesAsync();
    }

    private static AttemptResultDto ToResult(TestAttempt a) => new()
    {
        AttemptId = a.Id,
        TestId = a.TestId,
        TestTitle = a.TestTitle,
        StudentName = a.User?.FullName ?? "",
        Status = a.Status,
        Correct = a.CorrectCount,
        Incorrect = a.IncorrectCount,
        Unanswered = a.UnansweredCount,
        Total = a.TotalQuestions,
        Percent = a.ScorePercent,
        StartedAt = a.StartedAt,
        FinishedAt = a.FinishedAt,
        PassThresholdPercent = a.PassThresholdPercent,
        Passed = a.Passed,
        CanReview = a.Test?.AllowReview == true && a.Status != AttemptStatus.InProgress
    };

    public async Task<List<AttemptResultDto>> GetMyResultsAsync(CallContext ctx)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx);
        await FinalizeExpiredAsync(db, user.Id);
        var attempts = await db.Attempts.AsNoTracking().Include(a => a.Test).Include(a => a.User)
            .Where(a => a.UserId == user.Id && a.Status != AttemptStatus.InProgress)
            .OrderByDescending(a => a.StartedAt).ToListAsync();
        return attempts.Select(ToResult).ToList();
    }

    public async Task<AttemptReviewDto> GetAttemptReviewAsync(CallContext ctx, int attemptId)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx);
        var attempt = await db.Attempts.AsNoTracking().Include(a => a.Answers).Include(a => a.Test).Include(a => a.User)
                          .FirstOrDefaultAsync(a => a.Id == attemptId)
                      ?? throw new ApiException(ApiErrorCode.NotFound);

        var isStaff = user.Role >= UserRole.Teacher;
        if (!isStaff)
        {
            if (attempt.UserId != user.Id) throw new ApiException(ApiErrorCode.NotFound);
            if (attempt.Status == AttemptStatus.InProgress || attempt.Test?.AllowReview != true)
                throw new ApiException(ApiErrorCode.ReviewNotAllowed);
        }

        var snapshot = AttemptSnapshot.FromJson(attempt.SnapshotJson);
        var answers = attempt.Answers.ToDictionary(a => a.QuestionId, a => ScoreCalculator.ParseIds(a.SelectedOptionIds));
        var result = ToResult(attempt);
        result.CanReview = true;
        return new AttemptReviewDto
        {
            Result = result,
            Items = snapshot.Questions.Select((q, i) =>
            {
                var selected = answers.TryGetValue(q.QuestionId, out var s) ? s : Array.Empty<int>();
                return new ReviewItemDto
                {
                    Index = i + 1,
                    Text = q.Text,
                    Category = q.Category,
                    Explanation = q.Explanation,
                    IsMultiple = q.IsMultiple,
                    IsAnswered = selected.Length > 0,
                    IsCorrect = ScoreCalculator.IsCorrect(q, selected),
                    Options = q.Options.Select(o => new ReviewOptionDto { Text = o.Text, IsCorrect = o.IsCorrect, IsSelected = selected.Contains(o.Id) }).ToList()
                };
            }).ToList()
        };
    }
}

using System.Text.Json;
using ExamDesk.Core.Contracts;
using ExamDesk.Core.Domain;
using ExamDesk.Core.Excel;
using ExamDesk.Core.Qr;
using ExamDesk.Core.Security;
using Microsoft.EntityFrameworkCore;

namespace ExamDesk.Data;

public sealed partial class ExamApi
{
    // ---------------- Categories ----------------

    public async Task<List<CategoryDto>> GetCategoriesAsync(CallContext ctx)
    {
        await using var db = await OpenAsync();
        await AuthorizeAsync(db, ctx, UserRole.Teacher);
        return await db.Categories.AsNoTracking().OrderBy(c => c.Name)
            .Select(c => new CategoryDto
            {
                Id = c.Id,
                Name = c.Name,
                Description = c.Description,
                TestCount = db.Tests.Count(t => t.CategoryId == c.Id && !t.IsDeleted)
            }).ToListAsync();
    }

    public async Task<CategoryDto> SaveCategoryAsync(CallContext ctx, CategoryDto dto)
    {
        await using var db = await OpenAsync();
        var admin = await AuthorizeAsync(db, ctx, UserRole.Teacher);
        var name = (dto.Name ?? "").Trim();
        if (name.Length is 0 or > 100) throw Validation("Name");
        if (await db.Categories.AnyAsync(c => c.Name == name && c.Id != dto.Id)) throw new ApiException(ApiErrorCode.Conflict, "Name");

        var cat = dto.Id == 0 ? db.Categories.Add(new Category()).Entity
                              : await db.Categories.FirstOrDefaultAsync(c => c.Id == dto.Id) ?? throw new ApiException(ApiErrorCode.NotFound);
        cat.Name = name;
        cat.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : Truncate(dto.Description.Trim(), 500);
        Audit(db, AuditCategory.Content, dto.Id == 0 ? "CategoryCreated" : "CategoryUpdated", admin, name, true, ctx);
        await db.SaveChangesAsync();
        return new CategoryDto { Id = cat.Id, Name = cat.Name, Description = cat.Description };
    }

    public async Task DeleteCategoryAsync(CallContext ctx, int id)
    {
        await using var db = await OpenAsync();
        var admin = await AuthorizeAsync(db, ctx, UserRole.TestAdministrator);
        var cat = await db.Categories.FirstOrDefaultAsync(c => c.Id == id) ?? throw new ApiException(ApiErrorCode.NotFound);
        await db.Tests.Where(t => t.CategoryId == id).ForEachAsync(t => t.CategoryId = null);
        db.Categories.Remove(cat);
        Audit(db, AuditCategory.Content, "CategoryDeleted", admin, cat.Name, true, ctx);
        await db.SaveChangesAsync();
    }

    // ---------------- Tests ----------------

    public async Task<List<TestSummaryDto>> GetTestsAsync(CallContext ctx)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx, UserRole.Teacher);
        var manageAll = user.Role >= UserRole.TestAdministrator;
        return await db.Tests.AsNoTracking().Where(t => !t.IsDeleted).OrderBy(t => t.Title)
            .Select(t => new TestSummaryDto
            {
                OwnerId = t.CreatedById,
                OwnerName = db.Users.Where(u => u.Id == t.CreatedById).Select(u => u.FullName).FirstOrDefault(),
                IsSharedTemplate = t.IsSharedTemplate,
                CanEdit = manageAll || t.CreatedById == user.Id,
                Id = t.Id,
                Title = t.Title,
                Description = t.Description,
                CategoryId = t.CategoryId,
                CategoryName = t.Category != null ? t.Category.Name : null,
                QuestionCount = t.Questions.Count,
                TimeLimitMinutes = t.TimeLimitMinutes,
                PassThresholdPercent = t.PassThresholdPercent,
                IsPublished = t.IsPublished,
                OpenToAllStudents = t.OpenToAllStudents,
                MaxAttempts = t.MaxAttempts,
                Version = t.Version,
                UpdatedAt = t.UpdatedAt,
                AttemptCount = db.Attempts.Count(a => a.TestId == t.Id)
            }).ToListAsync();
    }

    public async Task<TestDetailDto> GetTestAsync(CallContext ctx, int id)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx, UserRole.Teacher);
        var test = await LoadTestAsync(db, id, tracking: false);
        EnsureCanEdit(user, test);
        return ToDetail(test);
    }

    /// <summary>Teachers manage their own tests; test and system administrators manage all tests.</summary>
    private static bool CanEdit(User user, Test test) => user.Role >= UserRole.TestAdministrator || test.CreatedById == user.Id;

    private static void EnsureCanEdit(User user, Test test)
    {
        if (!CanEdit(user, test)) throw new ApiException(ApiErrorCode.Forbidden, "NotOwner");
    }

    private static async Task<Test> LoadEditableAsync(ExamDbContext db, User user, int id)
    {
        var test = await db.Tests.FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted) ?? throw new ApiException(ApiErrorCode.NotFound);
        EnsureCanEdit(user, test);
        return test;
    }

    /// <summary>
    /// Creates an independent, unpublished copy owned by the caller. Allowed for own tests, for tests shared as templates
    /// in the teachers' library, and for administrators.
    /// </summary>
    public async Task<TestDetailDto> CopyTestAsync(CallContext ctx, int id, string? suffix = null)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx, UserRole.Teacher);
        var source = await LoadTestAsync(db, id, tracking: false);
        if (!CanEdit(user, source) && !source.IsSharedTemplate) throw new ApiException(ApiErrorCode.Forbidden, "NotShared");

        var now = Now;
        var copy = new Test
        {
            Title = Truncate($"{source.Title} ({(string.IsNullOrWhiteSpace(suffix) ? CopySuffix : Truncate(suffix.Trim(), 30))})", 200)!,
            Description = source.Description,
            CategoryId = source.CategoryId,
            TimeLimitMinutes = source.TimeLimitMinutes,
            PassThresholdPercent = source.PassThresholdPercent,
            ShuffleQuestions = source.ShuffleQuestions,
            ShuffleAnswers = source.ShuffleAnswers,
            AllowNavigation = source.AllowNavigation,
            AllowReview = source.AllowReview,
            MaxAttempts = source.MaxAttempts,
            QuestionsPerAttempt = source.QuestionsPerAttempt,
            OpenToAllStudents = source.OpenToAllStudents,
            IsPublished = false,
            IsSharedTemplate = false,
            CreatedAt = now,
            UpdatedAt = now,
            CreatedById = user.Id,
            Version = 1,
            Questions = source.Questions.OrderBy(q => q.OrderIndex).Select(Clone).ToList()
        };
        for (var i = 0; i < copy.Questions.Count; i++) copy.Questions[i].OrderIndex = i;
        db.Tests.Add(copy);
        await db.SaveChangesAsync();
        AddVersionSnapshot(db, copy, user);
        Audit(db, AuditCategory.Content, "TestCopied", user, $"#{source.Id} \"{source.Title}\" -> #{copy.Id}", true, ctx);
        await db.SaveChangesAsync();
        return ToDetail(copy);
    }

    /// <summary>Language-neutral marker added to the title of a copied test.</summary>
    public const string CopySuffix = "copy";

    private static async Task<Test> LoadTestAsync(ExamDbContext db, int id, bool tracking = true)
    {
        var q = db.Tests.Include(t => t.Questions).ThenInclude(q => q.Options).AsSplitQuery();
        if (!tracking) q = q.AsNoTracking();
        return await q.FirstOrDefaultAsync(t => t.Id == id && !t.IsDeleted) ?? throw new ApiException(ApiErrorCode.NotFound);
    }

    private static TestDetailDto ToDetail(Test t) => new()
    {
        Id = t.Id,
        Title = t.Title,
        Description = t.Description,
        CategoryId = t.CategoryId,
        TimeLimitMinutes = t.TimeLimitMinutes,
        PassThresholdPercent = t.PassThresholdPercent,
        ShuffleQuestions = t.ShuffleQuestions,
        ShuffleAnswers = t.ShuffleAnswers,
        AllowNavigation = t.AllowNavigation,
        AllowReview = t.AllowReview,
        MaxAttempts = t.MaxAttempts,
        QuestionsPerAttempt = t.QuestionsPerAttempt,
        IsPublished = t.IsPublished,
        OpenToAllStudents = t.OpenToAllStudents,
        IsSharedTemplate = t.IsSharedTemplate,
        AvailableFrom = t.AvailableFrom,
        AvailableUntil = t.AvailableUntil,
        Version = t.Version,
        UpdatedAt = t.UpdatedAt,
        Questions = t.Questions.OrderBy(q => q.OrderIndex).Select(q => new QuestionDto
        {
            Id = q.Id,
            ExternalId = q.ExternalId,
            Text = q.Text,
            Category = q.Category,
            Explanation = q.Explanation,
            Options = q.Options.OrderBy(o => o.OrderIndex).Select(o => new OptionDto { Id = o.Id, Text = o.Text, IsCorrect = o.IsCorrect }).ToList()
        }).ToList()
    };

    public async Task<TestDetailDto> SaveTestAsync(CallContext ctx, TestDetailDto dto)
    {
        ValidateTest(dto);
        await using var db = await OpenAsync();
        var admin = await AuthorizeAsync(db, ctx, UserRole.Teacher);
        if (dto.CategoryId is { } catId && !await db.Categories.AnyAsync(c => c.Id == catId)) throw Validation("Category");

        var now = Now;
        var isNew = dto.Id == 0;
        Test test;
        if (isNew)
        {
            test = new Test { CreatedAt = now, CreatedById = admin.Id, Version = 0 };
            db.Tests.Add(test);
        }
        else
        {
            test = await LoadTestAsync(db, dto.Id);
            EnsureCanEdit(admin, test);
        }

        var before = isNew ? null : ContentFingerprint(ToDetail(test));
        test.Title = dto.Title.Trim();
        test.Description = string.IsNullOrWhiteSpace(dto.Description) ? null : dto.Description.Trim();
        test.CategoryId = dto.CategoryId;
        test.TimeLimitMinutes = dto.TimeLimitMinutes;
        test.PassThresholdPercent = dto.PassThresholdPercent;
        test.ShuffleQuestions = dto.ShuffleQuestions;
        test.ShuffleAnswers = dto.ShuffleAnswers;
        test.AllowNavigation = dto.AllowNavigation;
        test.AllowReview = dto.AllowReview;
        test.MaxAttempts = dto.MaxAttempts;
        test.QuestionsPerAttempt = dto.QuestionsPerAttempt;
        test.IsSharedTemplate = dto.IsSharedTemplate;
        test.IsPublished = dto.IsPublished;
        test.OpenToAllStudents = dto.OpenToAllStudents;
        test.AvailableFrom = AsUtc(dto.AvailableFrom);
        test.AvailableUntil = AsUtc(dto.AvailableUntil);
        test.UpdatedAt = now;

        ReplaceQuestions(db, test, dto.Questions.Select((q, i) => (q, i)).Select(x => new Question
        {
            ExternalId = string.IsNullOrWhiteSpace(x.q.ExternalId) ? $"Q{x.i + 1:000}" : x.q.ExternalId.Trim(),
            Text = x.q.Text.Trim(),
            Category = string.IsNullOrWhiteSpace(x.q.Category) ? null : x.q.Category.Trim(),
            Explanation = string.IsNullOrWhiteSpace(x.q.Explanation) ? null : x.q.Explanation.Trim(),
            Options = x.q.Options.Where(o => !string.IsNullOrWhiteSpace(o.Text))
                .Select((o, j) => new AnswerOption { Text = o.Text.Trim(), IsCorrect = o.IsCorrect, OrderIndex = j }).ToList()
        }));

        var after = ContentFingerprint(ToDetail(test));
        if (isNew || before != after)
        {
            test.Version++;
            await db.SaveChangesAsync(); // assign ids before snapshot
            AddVersionSnapshot(db, test, admin);
        }
        Audit(db, AuditCategory.Content, isNew ? "TestCreated" : "TestUpdated", admin,
            $"#{test.Id} \"{test.Title}\" v{test.Version}, {test.Questions.Count} questions, published={test.IsPublished}", true, ctx);
        await db.SaveChangesAsync();
        return ToDetail(test);
    }

    private static void ValidateTest(TestDetailDto dto)
    {
        if (string.IsNullOrWhiteSpace(dto.Title) || dto.Title.Length > 200) throw Validation("Title");
        if (dto.TimeLimitMinutes is < 0 or > 1440) throw Validation("TimeLimit");
        if (dto.PassThresholdPercent is < 0 or > 100) throw Validation("PassThreshold");
        if (dto.MaxAttempts is < 0 or > 1000) throw Validation("MaxAttempts");
        if (dto.QuestionsPerAttempt < 0) throw Validation("QuestionsPerAttempt");
        if (dto.AvailableFrom is { } from && dto.AvailableUntil is { } until && from >= until) throw Validation("Availability");
        if (dto.IsPublished && dto.Questions.Count == 0) throw Validation("NoQuestions");

        var ids = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        for (var i = 0; i < dto.Questions.Count; i++)
        {
            var q = dto.Questions[i];
            var label = $"Question {i + 1}";
            if (string.IsNullOrWhiteSpace(q.Text) || q.Text.Length > 4000) throw Validation($"{label}: Text");
            var options = q.Options.Where(o => !string.IsNullOrWhiteSpace(o.Text)).ToList();
            if (options.Count < 2) throw Validation($"{label}: TooFewOptions");
            if (options.Count > QuestionExcelImporter.MaxOptions) throw Validation($"{label}: TooManyOptions");
            if (!options.Any(o => o.IsCorrect)) throw Validation($"{label}: NoCorrect");
            if (!string.IsNullOrWhiteSpace(q.ExternalId) && !ids.Add(q.ExternalId.Trim())) throw Validation($"{label}: DuplicateId");
        }
    }

    private static void ReplaceQuestions(ExamDbContext db, Test test, IEnumerable<Question> questions)
    {
        // Attempts keep their own snapshot, so replacing rows never changes historical results.
        db.Questions.RemoveRange(test.Questions);
        test.Questions.Clear();
        var i = 0;
        foreach (var q in questions)
        {
            q.OrderIndex = i++;
            test.Questions.Add(q);
        }
    }

    private static string ContentFingerprint(TestDetailDto d) => JsonSerializer.Serialize(new
    {
        d.Title, d.Description, d.CategoryId, d.TimeLimitMinutes, d.PassThresholdPercent, d.ShuffleQuestions, d.ShuffleAnswers,
        d.AllowNavigation, d.AllowReview, d.MaxAttempts, d.QuestionsPerAttempt, d.IsPublished, d.OpenToAllStudents,
        From = d.AvailableFrom?.Ticks, Until = d.AvailableUntil?.Ticks,
        Questions = d.Questions.Select(q => new { q.ExternalId, q.Text, q.Category, q.Explanation, Options = q.Options.Select(o => new { o.Text, o.IsCorrect }) })
    });

    private void AddVersionSnapshot(ExamDbContext db, Test test, User author)
    {
        db.TestVersions.Add(new TestVersion
        {
            TestId = test.Id,
            Version = test.Version,
            CreatedAt = Now,
            CreatedById = author.Id,
            CreatedByName = author.FullName,
            SnapshotJson = JsonSerializer.Serialize(ToDetail(test))
        });
    }

    public async Task DeleteTestAsync(CallContext ctx, int id)
    {
        await using var db = await OpenAsync();
        var admin = await AuthorizeAsync(db, ctx, UserRole.Teacher);
        var test = await LoadEditableAsync(db, admin, id);
        // Soft delete: results and version history stay intact.
        test.IsDeleted = true;
        test.IsPublished = false;
        test.UpdatedAt = Now;
        await db.AccessCodes.Where(c => c.TestId == id && !c.IsRevoked).ForEachAsync(c => c.IsRevoked = true);
        Audit(db, AuditCategory.Content, "TestDeleted", admin, $"#{test.Id} \"{test.Title}\"", true, ctx);
        await db.SaveChangesAsync();
    }

    public async Task<List<TestVersionDto>> GetTestVersionsAsync(CallContext ctx, int testId)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx, UserRole.Teacher);
        await LoadEditableAsync(db, user, testId);
        var versions = await db.TestVersions.AsNoTracking().Where(v => v.TestId == testId).OrderByDescending(v => v.Version).ToListAsync();
        return versions.Select(v => new TestVersionDto
        {
            Version = v.Version,
            CreatedAt = v.CreatedAt,
            CreatedByName = v.CreatedByName,
            QuestionCount = JsonSerializer.Deserialize<TestDetailDto>(v.SnapshotJson)?.Questions.Count ?? 0
        }).ToList();
    }

    // ---------------- Excel import ----------------

    public async Task<ImportReportDto> ImportQuestionsAsync(CallContext ctx, ImportRequest request)
    {
        await using var db = await OpenAsync();
        var admin = await AuthorizeAsync(db, ctx, UserRole.Teacher);
        if (request.Content.Length is 0 or > 20 * 1024 * 1024) throw Validation("File");

        var parsed = new QuestionExcelImporter().Parse(new MemoryStream(request.Content));
        var report = new ImportReportDto { QuestionsRead = parsed.Questions.Count };
        report.Errors.AddRange(parsed.Errors);
        report.Warnings.AddRange(parsed.Warnings);

        var test = await LoadTestAsync(db, request.TestId);
        EnsureCanEdit(admin, test);
        var existing = test.Questions.ToDictionary(q => q.ExternalId, StringComparer.OrdinalIgnoreCase);
        var incomingIds = parsed.Questions.Select(q => q.ExternalId).ToHashSet(StringComparer.OrdinalIgnoreCase);
        report.Updated = parsed.Questions.Count(q => existing.ContainsKey(q.ExternalId));
        report.Added = parsed.Questions.Count - report.Updated;
        if (request.Mode == ImportMode.Replace) report.Removed = existing.Keys.Count(k => !incomingIds.Contains(k));

        if (!parsed.IsValid)
        {
            Audit(db, AuditCategory.Content, "QuestionsImportRejected", admin, $"Test #{test.Id}: {parsed.Errors.Count} errors", false, ctx);
            await db.SaveChangesAsync();
            return report;
        }
        if (request.DryRun) return report;

        static Question Map(ParsedQuestion p) => new()
        {
            ExternalId = p.ExternalId,
            Text = p.Text,
            Category = p.Category,
            Explanation = p.Explanation,
            Options = p.Options.Select((o, i) => new AnswerOption { Text = o.Text, IsCorrect = o.IsCorrect, OrderIndex = i }).ToList()
        };

        List<Question> merged;
        if (request.Mode == ImportMode.Replace) merged = parsed.Questions.Select(Map).ToList();
        else
        {
            // Merge: keep existing order, overwrite questions with matching IDs, append new ones.
            var incoming = parsed.Questions.ToDictionary(p => p.ExternalId, StringComparer.OrdinalIgnoreCase);
            merged = test.Questions.OrderBy(q => q.OrderIndex)
                .Select(q => incoming.TryGetValue(q.ExternalId, out var p) ? Map(p) : Clone(q)).ToList();
            merged.AddRange(parsed.Questions.Where(p => !existing.ContainsKey(p.ExternalId)).Select(Map));
        }

        ReplaceQuestions(db, test, merged);
        test.Version++;
        test.UpdatedAt = Now;
        await db.SaveChangesAsync();
        AddVersionSnapshot(db, test, admin);
        Audit(db, AuditCategory.Content, "QuestionsImported", admin,
            $"Test #{test.Id} v{test.Version} ({request.Mode}): +{report.Added} ~{report.Updated} -{report.Removed}", true, ctx);
        await db.SaveChangesAsync();
        report.Applied = true;
        return report;
    }

    private static Question Clone(Question q) => new()
    {
        ExternalId = q.ExternalId,
        Text = q.Text,
        Category = q.Category,
        Explanation = q.Explanation,
        Options = q.Options.OrderBy(o => o.OrderIndex).Select(o => new AnswerOption { Text = o.Text, IsCorrect = o.IsCorrect, OrderIndex = o.OrderIndex }).ToList()
    };

    // ---------------- Access codes (QR) ----------------

    public async Task<AccessCodeDto> CreateAccessCodeAsync(CallContext ctx, AccessCodeRequest request)
    {
        await using var db = await OpenAsync();
        var admin = await AuthorizeAsync(db, ctx, UserRole.Teacher);
        if (request.ValidMinutes is < 1 or > 60 * 24 * 30) throw Validation("ValidMinutes");
        if (request.MaxUses is < 0 or > 100000) throw Validation("MaxUses");
        var (test, _) = await LoadForAccessCodesAsync(db, admin, request.TestId);

        string code;
        do code = Tokens.NewAccessCode();
        while (await db.AccessCodes.AnyAsync(c => c.Code == code));

        var entity = new AccessCode
        {
            TestId = test.Id,
            Code = code,
            CreatedAt = Now,
            CreatedById = admin.Id,
            ValidUntil = Now.AddMinutes(request.ValidMinutes),
            MaxUses = request.MaxUses
        };
        db.AccessCodes.Add(entity);
        Audit(db, AuditCategory.Content, "AccessCodeCreated", admin, $"Test #{test.Id}, valid {request.ValidMinutes} min, max uses {request.MaxUses}", true, ctx);
        await db.SaveChangesAsync();
        return ToDto(entity, test.Title);
    }

    public async Task<List<AccessCodeDto>> GetAccessCodesAsync(CallContext ctx, int testId)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx, UserRole.Teacher);
        var (_, canEdit) = await LoadForAccessCodesAsync(db, user, testId);
        // Supervisors who do not own the test only see the codes they handed out themselves.
        var codes = await db.AccessCodes.AsNoTracking().Include(c => c.Test).Where(c => c.TestId == testId && (canEdit || c.CreatedById == user.Id))
            .OrderByDescending(c => c.CreatedAt).ToListAsync();
        return codes.Select(c => ToDto(c, c.Test?.Title ?? "")).ToList();
    }

    public async Task RevokeAccessCodeAsync(CallContext ctx, int id)
    {
        await using var db = await OpenAsync();
        var admin = await AuthorizeAsync(db, ctx, UserRole.Teacher);
        var code = await db.AccessCodes.FirstOrDefaultAsync(c => c.Id == id) ?? throw new ApiException(ApiErrorCode.NotFound);
        var (_, canEdit) = await LoadForAccessCodesAsync(db, admin, code.TestId);
        if (!canEdit && code.CreatedById != admin.Id) throw new ApiException(ApiErrorCode.Forbidden);
        code.IsRevoked = true;
        Audit(db, AuditCategory.Content, "AccessCodeRevoked", admin, $"Test #{code.TestId}", true, ctx);
        await db.SaveChangesAsync();
    }

    /// <summary>
    /// Access codes: the author and administrators manage all codes of a test; a teacher supervising a class may hand out
    /// codes for any published test (and manage only the codes they created).
    /// </summary>
    private static async Task<(Test Test, bool CanEdit)> LoadForAccessCodesAsync(ExamDbContext db, User user, int testId)
    {
        var test = await db.Tests.FirstOrDefaultAsync(t => t.Id == testId && !t.IsDeleted) ?? throw new ApiException(ApiErrorCode.NotFound);
        var canEdit = CanEdit(user, test);
        if (!canEdit && !test.IsPublished) throw new ApiException(ApiErrorCode.Forbidden);
        return (test, canEdit);
    }

    private static AccessCodeDto ToDto(AccessCode c, string title) => new()
    {
        Id = c.Id,
        TestId = c.TestId,
        TestTitle = title,
        Code = c.Code,
        JoinUri = QrCodeService.BuildJoinUri(c.Code),
        CreatedAt = c.CreatedAt,
        ValidUntil = c.ValidUntil,
        MaxUses = c.MaxUses,
        UsedCount = c.UsedCount,
        IsRevoked = c.IsRevoked
    };
}

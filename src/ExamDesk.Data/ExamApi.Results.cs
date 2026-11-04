using ExamDesk.Core.Contracts;
using ExamDesk.Core.Domain;
using Microsoft.EntityFrameworkCore;

namespace ExamDesk.Data;

public sealed partial class ExamApi
{
    public async Task<List<ResultRowDto>> SearchResultsAsync(CallContext ctx, ResultFilter filter)
    {
        await using var db = await OpenAsync();
        await AuthorizeAsync(db, ctx, UserRole.Teacher);
        await FinalizeExpiredAsync(db);

        var q = db.Attempts.AsNoTracking().AsQueryable();
        if (filter.TestId is { } testId) q = q.Where(a => a.TestId == testId);
        if (AsUtc(filter.From) is { } from) q = q.Where(a => a.StartedAt >= from);
        if (AsUtc(filter.To) is { } to)
        {
            if (to.TimeOfDay == TimeSpan.Zero) to = to.AddDays(1); // a date means "up to the end of that day"
            q = q.Where(a => a.StartedAt < to);
        }
        if (!string.IsNullOrWhiteSpace(filter.StudentQuery))
        {
            var term = filter.StudentQuery.Trim().ToLower();
            q = q.Where(a => a.User!.FullName.ToLower().Contains(term) || a.User.Username.ToLower().Contains(term)
                             || (a.User.StudentNumber != null && a.User.StudentNumber.ToLower().Contains(term)));
        }

        return await q.OrderByDescending(a => a.StartedAt).Take(Math.Clamp(filter.Take, 1, 10000))
            .Select(a => new ResultRowDto
            {
                AttemptId = a.Id,
                TestId = a.TestId,
                TestTitle = a.TestTitle,
                StudentName = a.User!.FullName,
                Username = a.User.Username,
                StudentNumber = a.User.StudentNumber,
                Status = a.Status,
                StartedAt = a.StartedAt,
                FinishedAt = a.FinishedAt,
                Correct = a.CorrectCount,
                Total = a.TotalQuestions,
                Percent = a.ScorePercent,
                Passed = a.Passed
            }).ToListAsync();
    }

    public async Task<DashboardDto> GetDashboardAsync(CallContext ctx)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx);
        var now = Now;
        var weekAgo = now.AddDays(-7);
        var monthAgo = now.AddDays(-30);

        var attempts = db.Attempts.AsNoTracking().AsQueryable();
        if (user.Role == UserRole.Student) attempts = attempts.Where(a => a.UserId == user.Id);
        var finished = attempts.Where(a => a.Status != AttemptStatus.InProgress);

        var recentScores = await finished.Where(a => a.StartedAt >= monthAgo).Select(a => new { a.ScorePercent, a.Passed }).ToListAsync();
        var withThreshold = recentScores.Where(s => s.Passed != null).ToList();

        var dto = new DashboardDto
        {
            Students = user.Role == UserRole.Student ? 1 : await db.Users.CountAsync(u => u.Role == UserRole.Student && u.IsActive),
            Tests = await db.Tests.CountAsync(t => !t.IsDeleted),
            PublishedTests = await db.Tests.CountAsync(t => !t.IsDeleted && t.IsPublished),
            AttemptsLast7Days = await finished.CountAsync(a => a.StartedAt >= weekAgo),
            ActiveAttempts = await attempts.CountAsync(a => a.Status == AttemptStatus.InProgress),
            AveragePercent = recentScores.Count == 0 ? null : Math.Round(recentScores.Average(s => s.ScorePercent), 1),
            PassRate = withThreshold.Count == 0 ? null : Math.Round(withThreshold.Count(s => s.Passed == true) * 100.0 / withThreshold.Count, 1)
        };
        dto.Recent = await finished.OrderByDescending(a => a.FinishedAt).Take(6)
            .Select(a => new ResultRowDto
            {
                AttemptId = a.Id,
                TestId = a.TestId,
                TestTitle = a.TestTitle,
                StudentName = a.User!.FullName,
                Username = a.User.Username,
                Status = a.Status,
                StartedAt = a.StartedAt,
                FinishedAt = a.FinishedAt,
                Correct = a.CorrectCount,
                Total = a.TotalQuestions,
                Percent = a.ScorePercent,
                Passed = a.Passed
            }).ToListAsync();
        return dto;
    }

    // ---------------- Audit ----------------

    public async Task<List<AuditEntryDto>> SearchAuditAsync(CallContext ctx, AuditFilter filter)
    {
        await using var db = await OpenAsync();
        await AuthorizeAsync(db, ctx, UserRole.SystemAdministrator);
        var q = db.AuditLog.AsNoTracking().AsQueryable();
        if (filter.Category is { } cat) q = q.Where(e => e.Category == cat);
        if (filter.OnlyFailures == true) q = q.Where(e => !e.Success);
        if (AsUtc(filter.From) is { } from) q = q.Where(e => e.Timestamp >= from);
        if (AsUtc(filter.To) is { } to)
        {
            if (to.TimeOfDay == TimeSpan.Zero) to = to.AddDays(1);
            q = q.Where(e => e.Timestamp < to);
        }
        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var term = filter.Query.Trim().ToLower();
            q = q.Where(e => e.Action.ToLower().Contains(term) || (e.Username != null && e.Username.ToLower().Contains(term))
                             || (e.Details != null && e.Details.ToLower().Contains(term)));
        }
        return await q.OrderByDescending(e => e.Id).Take(Math.Clamp(filter.Take, 1, 10000))
            .Select(e => new AuditEntryDto
            {
                Id = e.Id, Timestamp = e.Timestamp, Category = e.Category, Action = e.Action, Success = e.Success,
                Username = e.Username, Details = e.Details, Client = e.Client
            }).ToListAsync();
    }

    // ---------------- Data retention (GDPR) ----------------

    public async Task<RetentionReportDto> RunRetentionAsync(CallContext ctx)
    {
        await using var db = await OpenAsync();
        var admin = await AuthorizeAsync(db, ctx, UserRole.SystemAdministrator);
        return await RunRetentionCoreAsync(db, admin, ctx);
    }

    /// <summary>Scheduled run (server background job / desktop start-up). Executes at most once per day.</summary>
    public async Task<RetentionReportDto?> RunScheduledRetentionAsync()
    {
        await using var db = await OpenAsync();
        var last = await db.Settings.FirstOrDefaultAsync(s => s.Key == "Retention.LastRun");
        if (last is not null && DateTime.TryParse(last.Value, null, System.Globalization.DateTimeStyles.RoundtripKind, out var lastRun)
            && Now - lastRun < TimeSpan.FromHours(23))
            return null;
        return await RunRetentionCoreAsync(db, null, new CallContext(null, "scheduler"));
    }

    private async Task<RetentionReportDto> RunRetentionCoreAsync(ExamDbContext db, User? admin, CallContext ctx)
    {
        var r = _options.Retention;
        var now = Now;
        var report = new RetentionReportDto { RunAt = now };

        // 1. Deactivated student accounts: personal data removed after the retention period (results stay, anonymized).
        var accountLimit = now.AddMonths(-r.DeactivatedAccountMonths);
        var expiredAccounts = await db.Users
            .Where(u => !u.IsActive && !u.IsAnonymized && u.Role == UserRole.Student && u.DeactivatedAt != null && u.DeactivatedAt < accountLimit)
            .ToListAsync();
        foreach (var u in expiredAccounts) Anonymize(u);
        report.AnonymizedUsers = expiredAccounts.Count;
        await db.SaveChangesAsync();

        // 2. Test results older than the retention period.
        var resultLimit = now.AddYears(-r.ResultYears);
        var oldAttempts = db.Attempts.Where(a => a.Status != AttemptStatus.InProgress && a.StartedAt < resultLimit);
        await db.AttemptAnswers.Where(x => oldAttempts.Select(a => a.Id).Contains(x.AttemptId)).ExecuteDeleteAsync();
        await db.AccessCodeRedemptions.Where(x => x.AttemptId != null && oldAttempts.Select(a => a.Id).Contains(x.AttemptId.Value)).ExecuteDeleteAsync();
        report.DeletedAttempts = await oldAttempts.ExecuteDeleteAsync();

        // 3. Logs by category.
        var loginLimit = now.AddMonths(-r.LoginLogMonths);
        var adminLimit = now.AddMonths(-r.AdminLogMonths);
        var securityLimit = now.AddYears(-r.SecurityLogYears);
        report.DeletedLoginLogs = await db.AuditLog.Where(e => e.Category == AuditCategory.Authentication && e.Timestamp < loginLimit).ExecuteDeleteAsync();
        report.DeletedAdminLogs = await db.AuditLog.Where(e =>
            (e.Category == AuditCategory.Administration || e.Category == AuditCategory.Content || e.Category == AuditCategory.TestActivity)
            && e.Timestamp < adminLimit).ExecuteDeleteAsync();
        report.DeletedSecurityLogs = await db.AuditLog.Where(e =>
            (e.Category == AuditCategory.Security || e.Category == AuditCategory.DataProtection) && e.Timestamp < securityLimit).ExecuteDeleteAsync();

        // 4. Historical test versions (the current version of each test is always kept).
        var versionLimit = now.AddMonths(-r.TestVersionMonths);
        report.DeletedTestVersions = await db.TestVersions
            .Where(v => v.CreatedAt < versionLimit && db.Tests.Any(t => t.Id == v.TestId && t.Version != v.Version))
            .ExecuteDeleteAsync();

        // 5. Expired sessions.
        var sessionLimit = now.AddDays(-30);
        report.DeletedSessions = await db.Sessions.Where(s => s.ExpiresAt < sessionLimit || (s.RevokedAt != null && s.RevokedAt < sessionLimit)).ExecuteDeleteAsync();

        Audit(db, AuditCategory.DataProtection, "RetentionRun", admin,
            $"anonymized={report.AnonymizedUsers}, results={report.DeletedAttempts}, loginLogs={report.DeletedLoginLogs}, adminLogs={report.DeletedAdminLogs}, " +
            $"securityLogs={report.DeletedSecurityLogs}, versions={report.DeletedTestVersions}, sessions={report.DeletedSessions}", true, ctx, admin is null ? "system" : null);

        var setting = await db.Settings.FirstOrDefaultAsync(s => s.Key == "Retention.LastRun");
        if (setting is null) db.Settings.Add(setting = new AppSetting { Key = "Retention.LastRun" });
        setting.Value = now.ToString("O");
        await db.SaveChangesAsync();
        return report;
    }
}

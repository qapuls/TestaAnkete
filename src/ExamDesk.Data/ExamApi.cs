using ExamDesk.Core.Contracts;
using ExamDesk.Core.Domain;
using ExamDesk.Core.Security;
using Microsoft.EntityFrameworkCore;

namespace ExamDesk.Data;

public sealed class RetentionOptions
{
    public int DeactivatedAccountMonths { get; set; } = 12;
    public int ResultYears { get; set; } = 5;
    public int LoginLogMonths { get; set; } = 12;
    public int AdminLogMonths { get; set; } = 24;
    public int SecurityLogYears { get; set; } = 5;
    public int TestVersionMonths { get; set; } = 24;
}

public sealed class ExamApiOptions
{
    public TimeSpan SessionLifetime { get; set; } = TimeSpan.FromHours(8);
    public int MaxFailedLogins { get; set; } = 5;
    public TimeSpan LockoutDuration { get; set; } = TimeSpan.FromMinutes(15);
    /// <summary>Tolerance for network latency when an answer arrives right at the deadline.</summary>
    public TimeSpan AttemptGrace { get; set; } = TimeSpan.FromSeconds(30);
    public string MfaIssuer { get; set; } = "ExamDesk";
    public RetentionOptions Retention { get; set; } = new();
}

/// <summary>Who is calling: the bearer session token and a client descriptor (IP address or machine name) for the audit log.</summary>
public readonly record struct CallContext(string? Token, string? Client);

/// <summary>
/// The single business layer. Every rule (authorization, lockout, timing, scoring, auditing) lives here,
/// so it is enforced identically in the offline demo and behind the REST server.
/// </summary>
public sealed partial class ExamApi
{
    private readonly IDbContextFactory<ExamDbContext> _dbFactory;
    private readonly TimeProvider _clock;
    private readonly PasswordHasher _hasher;
    private readonly ExamApiOptions _options;

    public ExamApi(IDbContextFactory<ExamDbContext> dbFactory, TimeProvider clock, PasswordHasher hasher, ExamApiOptions options)
    {
        _dbFactory = dbFactory;
        _clock = clock;
        _hasher = hasher;
        _options = options;
    }

    public ExamApiOptions Options => _options;

    private DateTime Now => _clock.GetUtcNow().UtcDateTime;

    private Task<ExamDbContext> OpenAsync() => _dbFactory.CreateDbContextAsync();

    public ServerInfoDto Ping() => new()
    {
        Version = typeof(ExamApi).Assembly.GetName().Version?.ToString(3) ?? "1.0.0",
        ServerTime = Now
    };

    private async Task<User> AuthorizeAsync(ExamDbContext db, CallContext ctx, UserRole minRole = UserRole.Student, bool allowPendingPasswordChange = false)
    {
        if (string.IsNullOrWhiteSpace(ctx.Token)) throw new ApiException(ApiErrorCode.Unauthorized);
        var hash = Tokens.Sha256(ctx.Token);
        var now = Now;
        var session = await db.Sessions.Include(s => s.User).FirstOrDefaultAsync(s => s.TokenHash == hash);
        if (session is null || session.RevokedAt != null || session.ExpiresAt <= now)
            throw new ApiException(ApiErrorCode.SessionExpired);

        var user = session.User!;
        if (!user.IsActive || user.IsAnonymized) throw new ApiException(ApiErrorCode.Unauthorized);
        if (user.MustChangePassword && !allowPendingPasswordChange) throw new ApiException(ApiErrorCode.Forbidden, "PasswordChangeRequired");

        if (user.Role < minRole)
        {
            Audit(db, AuditCategory.Security, "AccessDenied", user, $"Required role {minRole}", false, ctx);
            await db.SaveChangesAsync();
            throw new ApiException(ApiErrorCode.Forbidden);
        }

        // Sliding expiration, written at most once a minute to keep load low with many concurrent students.
        if (now - session.LastSeenAt > TimeSpan.FromMinutes(1))
        {
            session.LastSeenAt = now;
            session.ExpiresAt = now + _options.SessionLifetime;
            await db.SaveChangesAsync();
        }
        return user;
    }

    private void Audit(ExamDbContext db, AuditCategory category, string action, User? user, string? details = null,
        bool success = true, CallContext ctx = default, string? username = null)
    {
        db.AuditLog.Add(new AuditEntry
        {
            Timestamp = Now,
            Category = category,
            Action = action,
            Success = success,
            UserId = user?.Id,
            Username = Truncate(username ?? user?.Username, 64),
            Details = Truncate(details, 2000),
            Client = Truncate(ctx.Client, 200)
        });
    }

    private static string? Truncate(string? s, int max) => s is null || s.Length <= max ? s : s[..max];

    /// <summary>All timestamps are stored in UTC; clients may send local or UTC values.</summary>
    private static DateTime? AsUtc(DateTime? d) => d is null ? null
        : d.Value.Kind == DateTimeKind.Local ? d.Value.ToUniversalTime() : DateTime.SpecifyKind(d.Value, DateTimeKind.Utc);

    private static ApiException Validation(string detail) => new(ApiErrorCode.Validation, detail);

    private static UserDto ToDto(User u, DateTime now) => new()
    {
        Id = u.Id,
        Username = u.Username,
        FullName = u.FullName,
        Email = u.Email,
        StudentNumber = u.StudentNumber,
        Role = u.Role,
        IsActive = u.IsActive,
        IsLocked = u.LockoutUntil > now,
        MfaEnabled = u.MfaEnabled,
        IsAnonymized = u.IsAnonymized,
        CreatedAt = u.CreatedAt,
        LastLoginAt = u.LastLoginAt
    };
}

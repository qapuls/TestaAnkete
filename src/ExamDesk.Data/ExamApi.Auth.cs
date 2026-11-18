using System.Text.RegularExpressions;
using ExamDesk.Core.Contracts;
using ExamDesk.Core.Domain;
using ExamDesk.Core.Security;
using Microsoft.EntityFrameworkCore;

namespace ExamDesk.Data;

public sealed partial class ExamApi
{
    private static readonly Regex UsernamePattern = new(@"^[a-z0-9._@-]{3,64}$", RegexOptions.CultureInvariant);
    private static readonly Regex EmailPattern = new(@"^[^@\s]+@[^@\s]+\.[^@\s]+$", RegexOptions.CultureInvariant);

    public async Task<LoginResult> LoginAsync(CallContext ctx, LoginRequest request)
    {
        await using var db = await OpenAsync();
        var username = (request.Username ?? "").Trim().ToLowerInvariant();
        var now = Now;
        var user = await db.Users.FirstOrDefaultAsync(u => u.Username == username);

        if (user is null)
        {
            _hasher.Verify(request.Password ?? "", _hasher.DummyHash); // equalize timing
            Audit(db, AuditCategory.Authentication, "LoginFailed", null, "Unknown username", false, ctx, username);
            await db.SaveChangesAsync();
            return new LoginResult { Status = LoginStatus.InvalidCredentials, RemainingAttempts = _options.MaxFailedLogins };
        }

        if (user.LockoutUntil > now)
        {
            Audit(db, AuditCategory.Security, "LoginWhileLocked", user, null, false, ctx);
            await db.SaveChangesAsync();
            return new LoginResult { Status = LoginStatus.Locked, LockedUntil = user.LockoutUntil };
        }

        if (!_hasher.Verify(request.Password ?? "", user.PasswordHash))
            return await RegisterFailureAsync(db, user, "LoginFailed", ctx, LoginStatus.InvalidCredentials);

        if (!user.IsActive || user.IsAnonymized)
        {
            Audit(db, AuditCategory.Authentication, "LoginInactive", user, null, false, ctx);
            await db.SaveChangesAsync();
            return new LoginResult { Status = LoginStatus.Inactive };
        }

        if (user.MfaEnabled && user.MfaSecret is not null)
        {
            if (string.IsNullOrWhiteSpace(request.MfaCode))
                return new LoginResult { Status = LoginStatus.MfaRequired };
            var step = Totp.Verify(user.MfaSecret, request.MfaCode, _clock.GetUtcNow(), user.LastMfaStep);
            if (step is null)
                return await RegisterFailureAsync(db, user, "MfaFailed", ctx, LoginStatus.MfaInvalid);
            user.LastMfaStep = step.Value;
        }

        user.FailedLoginCount = 0;
        user.LockoutUntil = null;
        user.LastLoginAt = now;

        var token = Tokens.NewSessionToken();
        var session = new UserSession
        {
            TokenHash = Tokens.Sha256(token),
            UserId = user.Id,
            CreatedAt = now,
            LastSeenAt = now,
            ExpiresAt = now + _options.SessionLifetime,
            Client = Truncate(ctx.Client, 200)
        };
        db.Sessions.Add(session);
        Audit(db, AuditCategory.Authentication, "LoginSucceeded", user, user.MfaEnabled ? "MFA" : null, true, ctx);
        await db.SaveChangesAsync();

        return new LoginResult
        {
            Status = LoginStatus.Success,
            Session = new SessionInfo
            {
                Token = token,
                UserId = user.Id,
                Username = user.Username,
                FullName = user.FullName,
                Role = user.Role,
                MfaEnabled = user.MfaEnabled,
                MustChangePassword = user.MustChangePassword,
                ExpiresAt = session.ExpiresAt
            }
        };
    }

    private async Task<LoginResult> RegisterFailureAsync(ExamDbContext db, User user, string action, CallContext ctx, LoginStatus status)
    {
        user.FailedLoginCount++;
        Audit(db, AuditCategory.Authentication, action, user, $"Failed attempt {user.FailedLoginCount}", false, ctx);
        if (user.FailedLoginCount >= _options.MaxFailedLogins)
        {
            user.LockoutUntil = Now + _options.LockoutDuration;
            user.FailedLoginCount = 0;
            Audit(db, AuditCategory.Security, "AccountLocked", user, $"Locked until {user.LockoutUntil:u} after {_options.MaxFailedLogins} failed attempts", false, ctx);
            await db.SaveChangesAsync();
            return new LoginResult { Status = LoginStatus.Locked, LockedUntil = user.LockoutUntil };
        }
        await db.SaveChangesAsync();
        return new LoginResult { Status = status, RemainingAttempts = _options.MaxFailedLogins - user.FailedLoginCount };
    }

    public async Task LogoutAsync(CallContext ctx)
    {
        if (string.IsNullOrWhiteSpace(ctx.Token)) return;
        await using var db = await OpenAsync();
        var hash = Tokens.Sha256(ctx.Token);
        var session = await db.Sessions.Include(s => s.User).FirstOrDefaultAsync(s => s.TokenHash == hash);
        if (session is null || session.RevokedAt != null) return;
        session.RevokedAt = Now;
        Audit(db, AuditCategory.Authentication, "Logout", session.User, null, true, ctx);
        await db.SaveChangesAsync();
    }

    public async Task ChangePasswordAsync(CallContext ctx, ChangePasswordRequest request)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx, allowPendingPasswordChange: true);
        if (!_hasher.Verify(request.CurrentPassword ?? "", user.PasswordHash))
        {
            Audit(db, AuditCategory.Security, "PasswordChangeFailed", user, "Wrong current password", false, ctx);
            await db.SaveChangesAsync();
            throw new ApiException(ApiErrorCode.InvalidCredentials);
        }
        EnsurePasswordPolicy(request.NewPassword);
        if (request.NewPassword == request.CurrentPassword) throw new ApiException(ApiErrorCode.PasswordPolicy, "Password.Rule.Different");

        user.PasswordHash = _hasher.Hash(request.NewPassword);
        user.MustChangePassword = false;
        // Sign out every other session of this user.
        var current = Tokens.Sha256(ctx.Token!);
        await db.Sessions.Where(s => s.UserId == user.Id && s.TokenHash != current && s.RevokedAt == null)
            .ForEachAsync(s => s.RevokedAt = Now);
        Audit(db, AuditCategory.Security, "PasswordChanged", user, null, true, ctx);
        await db.SaveChangesAsync();
    }

    private static void EnsurePasswordPolicy(string? password)
    {
        var problems = PasswordPolicy.Validate(password);
        if (problems.Count > 0) throw new ApiException(ApiErrorCode.PasswordPolicy, string.Join(";", problems));
    }

    public async Task<MfaSetupDto> BeginMfaSetupAsync(CallContext ctx)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx);
        var secret = Totp.GenerateSecret();
        user.PendingMfaSecret = secret;
        await db.SaveChangesAsync();
        return new MfaSetupDto { Secret = secret, OtpAuthUri = Totp.BuildUri(_options.MfaIssuer, user.Username, secret) };
    }

    public async Task ConfirmMfaSetupAsync(CallContext ctx, string code)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx);
        if (user.PendingMfaSecret is null) throw Validation("No MFA setup in progress");
        var step = Totp.Verify(user.PendingMfaSecret, code, _clock.GetUtcNow(), 0);
        if (step is null) throw new ApiException(ApiErrorCode.MfaInvalid);
        user.MfaSecret = user.PendingMfaSecret;
        user.PendingMfaSecret = null;
        user.MfaEnabled = true;
        user.LastMfaStep = step.Value;
        Audit(db, AuditCategory.Security, "MfaEnabled", user, null, true, ctx);
        await db.SaveChangesAsync();
    }

    public async Task DisableMfaAsync(CallContext ctx, string currentPassword)
    {
        await using var db = await OpenAsync();
        var user = await AuthorizeAsync(db, ctx);
        if (!_hasher.Verify(currentPassword ?? "", user.PasswordHash)) throw new ApiException(ApiErrorCode.InvalidCredentials);
        user.MfaEnabled = false;
        user.MfaSecret = null;
        user.PendingMfaSecret = null;
        Audit(db, AuditCategory.Security, "MfaDisabled", user, null, true, ctx);
        await db.SaveChangesAsync();
    }

    // ---------------- Users ----------------

    public async Task<List<UserDto>> GetUsersAsync(CallContext ctx, UserFilter filter)
    {
        await using var db = await OpenAsync();
        await AuthorizeAsync(db, ctx, UserRole.SystemAdministrator);
        var q = db.Users.AsNoTracking().AsQueryable();
        if (filter.Role is { } role) q = q.Where(u => u.Role == role);
        if (!filter.IncludeInactive) q = q.Where(u => u.IsActive);
        if (!string.IsNullOrWhiteSpace(filter.Query))
        {
            var term = filter.Query.Trim().ToLower();
            q = q.Where(u => u.Username.ToLower().Contains(term) || u.FullName.ToLower().Contains(term)
                             || (u.Email != null && u.Email.ToLower().Contains(term))
                             || (u.StudentNumber != null && u.StudentNumber.ToLower().Contains(term)));
        }
        var now = Now;
        var users = await q.OrderBy(u => u.Role).ThenBy(u => u.FullName).ToListAsync();
        return users.Select(u => ToDto(u, now)).ToList();
    }

    public async Task<UserDto> SaveUserAsync(CallContext ctx, UserSaveRequest request)
    {
        await using var db = await OpenAsync();
        var admin = await AuthorizeAsync(db, ctx, UserRole.SystemAdministrator);

        var username = (request.Username ?? "").Trim().ToLowerInvariant();
        if (!UsernamePattern.IsMatch(username)) throw Validation("Username");
        if (string.IsNullOrWhiteSpace(request.FullName) || request.FullName.Length > 200) throw Validation("FullName");
        var email = string.IsNullOrWhiteSpace(request.Email) ? null : request.Email.Trim();
        if (email is not null && (email.Length > 254 || !EmailPattern.IsMatch(email))) throw Validation("Email");
        var studentNo = string.IsNullOrWhiteSpace(request.StudentNumber) ? null : request.StudentNumber.Trim();
        if (studentNo?.Length > 32) throw Validation("StudentNumber");
        if (!Enum.IsDefined(request.Role)) throw Validation("Role");
        if (await db.Users.AnyAsync(u => u.Username == username && u.Id != (request.Id ?? 0)))
            throw new ApiException(ApiErrorCode.Conflict, "Username");

        var now = Now;
        User user;
        if (request.Id is null or 0)
        {
            EnsurePasswordPolicy(request.NewPassword);
            user = new User { CreatedAt = now, PasswordHash = _hasher.Hash(request.NewPassword!) };
            db.Users.Add(user);
        }
        else
        {
            user = await db.Users.FirstOrDefaultAsync(u => u.Id == request.Id) ?? throw new ApiException(ApiErrorCode.NotFound);
            if (user.IsAnonymized) throw new ApiException(ApiErrorCode.Conflict, "Anonymized");
            if (user.Id == admin.Id && (!request.IsActive || request.Role != UserRole.SystemAdministrator))
                throw new ApiException(ApiErrorCode.Conflict, "Self");
            if (!string.IsNullOrEmpty(request.NewPassword))
            {
                EnsurePasswordPolicy(request.NewPassword);
                user.PasswordHash = _hasher.Hash(request.NewPassword);
                await db.Sessions.Where(s => s.UserId == user.Id && s.RevokedAt == null).ForEachAsync(s => s.RevokedAt = now);
                Audit(db, AuditCategory.Security, "PasswordReset", admin, $"User {user.Username}", true, ctx);
            }
            if (user.Role != request.Role)
                Audit(db, AuditCategory.Security, "RoleChanged", admin, $"User {user.Username}: {user.Role} -> {request.Role}", true, ctx);
        }

        if (user.IsActive && !request.IsActive)
        {
            user.DeactivatedAt = now;
            if (user.Id != 0)
                await db.Sessions.Where(s => s.UserId == user.Id && s.RevokedAt == null).ForEachAsync(s => s.RevokedAt = now);
        }
        if (request.IsActive) user.DeactivatedAt = null;

        user.Username = username;
        user.FullName = request.FullName.Trim();
        user.Email = email;
        user.StudentNumber = studentNo;
        user.Role = request.Role;
        user.IsActive = request.IsActive;
        user.MustChangePassword = request.MustChangePassword;

        Audit(db, AuditCategory.Administration, request.Id is null or 0 ? "UserCreated" : "UserUpdated", admin,
            $"User {username} ({request.Role}), active={request.IsActive}", true, ctx);
        await db.SaveChangesAsync();
        return ToDto(user, now);
    }

    /// <summary>
    /// Creates many accounts at once from an Excel list (system administrator only). Each new user gets a random temporary
    /// password that is returned once and must be changed at the first sign-in. Rows with problems are skipped and reported.
    /// </summary>
    public async Task<List<UserImportResultDto>> ImportUsersAsync(CallContext ctx, List<UserImportRow> rows)
    {
        await using var db = await OpenAsync();
        var admin = await AuthorizeAsync(db, ctx, UserRole.SystemAdministrator);
        if (rows.Count > ExamDesk.Core.Excel.UserListExcel.MaxRows) throw Validation("Rows");

        var taken = (await db.Users.Select(u => u.Username).ToListAsync()).ToHashSet(StringComparer.Ordinal);
        var results = new List<UserImportResultDto>();
        var created = new List<User>();
        var now = Now;
        foreach (var row in rows)
        {
            var result = new UserImportResultDto { RowNumber = row.RowNumber, FullName = (row.FullName ?? "").Trim(), Role = row.Role };
            results.Add(result);
            var email = string.IsNullOrWhiteSpace(row.Email) ? null : row.Email.Trim();
            var studentNo = string.IsNullOrWhiteSpace(row.StudentNumber) ? null : row.StudentNumber.Trim();
            if (result.FullName.Length is 0 or > 200) { result.Error = "Users.Import.NoName"; continue; }
            if (!Enum.IsDefined(row.Role)) { result.Error = "Users.Import.BadRole"; continue; }
            if (email is not null && (email.Length > 254 || !EmailPattern.IsMatch(email))) { result.Error = "Users.Import.BadEmail"; continue; }
            if (studentNo?.Length > 32) { result.Error = "Users.Import.BadStudentId"; continue; }

            string username;
            if (!string.IsNullOrWhiteSpace(row.Username))
            {
                username = row.Username.Trim().ToLowerInvariant();
                if (!UsernamePattern.IsMatch(username)) { result.Error = "Users.Import.BadUsername"; result.Username = username; continue; }
                if (taken.Contains(username)) { result.Error = "Users.Import.UsernameTaken"; result.Username = username; continue; }
            }
            else
            {
                // Generated from the name; a number is added when the name is already used (janis.berzins2).
                var baseName = ExamDesk.Core.Excel.UserListExcel.UsernameFromName(result.FullName);
                username = baseName;
                for (var n = 2; taken.Contains(username); n++) username = baseName + n;
            }
            taken.Add(username);
            result.Username = username;
            result.TemporaryPassword = Tokens.NewTemporaryPassword();
            created.Add(new User
            {
                Username = username, FullName = result.FullName, Email = email, StudentNumber = studentNo, Role = row.Role,
                IsActive = true, MustChangePassword = true, CreatedAt = now, PasswordHash = _hasher.Hash(result.TemporaryPassword)
            });
        }
        if (created.Count > 0)
        {
            db.Users.AddRange(created);
            Audit(db, AuditCategory.Administration, "UsersImported", admin,
                string.Join(", ", created.GroupBy(u => u.Role).Select(g => $"{g.Key}: {g.Count()}")), true, ctx);
            await db.SaveChangesAsync();
        }
        return results;
    }

    public async Task UnlockUserAsync(CallContext ctx, int userId)
    {
        await using var db = await OpenAsync();
        var admin = await AuthorizeAsync(db, ctx, UserRole.SystemAdministrator);
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId) ?? throw new ApiException(ApiErrorCode.NotFound);
        user.LockoutUntil = null;
        user.FailedLoginCount = 0;
        Audit(db, AuditCategory.Administration, "UserUnlocked", admin, $"User {user.Username}", true, ctx);
        await db.SaveChangesAsync();
    }

    public async Task AnonymizeUserAsync(CallContext ctx, int userId)
    {
        await using var db = await OpenAsync();
        var admin = await AuthorizeAsync(db, ctx, UserRole.SystemAdministrator);
        if (admin.Id == userId) throw new ApiException(ApiErrorCode.Conflict, "Self");
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == userId) ?? throw new ApiException(ApiErrorCode.NotFound);
        Anonymize(user);
        await db.Sessions.Where(s => s.UserId == user.Id && s.RevokedAt == null).ForEachAsync(s => s.RevokedAt = Now);
        Audit(db, AuditCategory.DataProtection, "UserAnonymized", admin, $"User #{user.Id}", true, ctx);
        await db.SaveChangesAsync();
    }

    /// <summary>Removes personal data but keeps the row so that results remain countable in statistics.</summary>
    private void Anonymize(User user)
    {
        user.Username = $"anon-{user.Id}-{Tokens.NewAccessCode(6).ToLowerInvariant()}";
        user.FullName = $"Anonymized #{user.Id}";
        user.Email = null;
        user.StudentNumber = null;
        user.PasswordHash = "";
        user.MfaEnabled = false;
        user.MfaSecret = null;
        user.PendingMfaSecret = null;
        user.IsActive = false;
        user.DeactivatedAt ??= Now;
        user.IsAnonymized = true;
    }
}

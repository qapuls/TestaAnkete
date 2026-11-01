using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.IdentityModel.Tokens;
using Npgsql;
using StudentTesting.Api.Contracts;
using StudentTesting.Api.Data;
using StudentTesting.Api.Domain;
using StudentTesting.Api.Security;

namespace StudentTesting.Api.Endpoints;

public static class AuthEndpoints
{
    public static IEndpointRouteBuilder MapAuthEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/auth").WithTags("Authentication");

        group.MapPost("/login", async (
            LoginRequest request,
            TestingDbContext db,
            AuditWriter audit,
            IConfiguration configuration,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrEmpty(request.Password) ||
                Encoding.UTF8.GetByteCount(request.Password) > 72)
                return Results.BadRequest(new ApiError("Enter a valid email and password."));

            var normalizedEmail = request.Email.Trim().ToUpperInvariant();
            var user = await db.Users.SingleOrDefaultAsync(
                item => item.NormalizedEmail == normalizedEmail,
                cancellationToken);

            if (user is null)
            {
                await audit.WriteAsync(null, "LoginFailed", "Unknown account", cancellationToken);
                return Results.Unauthorized();
            }

            var now = DateTimeOffset.UtcNow;
            if (!user.IsActive || (user.LockedUntilUtc is not null && user.LockedUntilUtc > now))
            {
                await audit.WriteAsync(user.Id, "LoginFailed", "Inactive or locked account", cancellationToken);
                return Results.Unauthorized();
            }

            if (user.PasswordHash is null || !BCrypt.Net.BCrypt.Verify(request.Password, user.PasswordHash))
            {
                user.FailedLoginAttempts++;
                if (user.FailedLoginAttempts >= 5)
                {
                    user.LockedUntilUtc = now.AddMinutes(15);
                    user.FailedLoginAttempts = 0;
                }

                await db.SaveChangesAsync(cancellationToken);
                await audit.WriteAsync(user.Id, "LoginFailed", "Invalid credentials", cancellationToken);
                return Results.Unauthorized();
            }

            user.FailedLoginAttempts = 0;
            user.LockedUntilUtc = null;
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(user.Id, "LoginSucceeded", cancellationToken: cancellationToken);

            return Results.Ok(CreateLoginResponse(user, now, configuration));
        }).AllowAnonymous().RequireRateLimiting("login");

        group.MapPost("/microsoft/exchange", async (
            MicrosoftTokenExchangeRequest request,
            EntraIdentityTokenValidator tokenValidator,
            TestingDbContext db,
            AuditWriter audit,
            IConfiguration configuration,
            CancellationToken cancellationToken) =>
        {
            if (!tokenValidator.IsConfigured)
                return Results.Problem("Microsoft Entra sign-in is not configured on this server.", statusCode: StatusCodes.Status503ServiceUnavailable);

            ClaimsPrincipal identity;
            try
            {
                identity = await tokenValidator.ValidateAsync(request.IdToken, cancellationToken);
            }
            catch (SecurityTokenException)
            {
                await audit.WriteAsync(null, "MicrosoftLoginFailed", "Invalid identity token", cancellationToken);
                return Results.Unauthorized();
            }

            var tenantId = identity.FindFirst("tid")?.Value;
            var objectId = identity.FindFirst("oid")?.Value;
            var assignedRoles = identity.FindAll("roles")
                .Select(claim => claim.Value)
                .Distinct(StringComparer.Ordinal)
                .ToArray();
            if (!Guid.TryParse(tenantId, out var parsedTenantId) ||
                !Guid.TryParse(objectId, out var parsedObjectId) ||
                assignedRoles.Length != 1 ||
                assignedRoles[0] is not (Roles.Student or Roles.Teacher or Roles.TestAdministrator or Roles.SystemAdministrator))
            {
                await audit.WriteAsync(null, "MicrosoftLoginFailed", "Missing or invalid tenant, user, or app-role assignment", cancellationToken);
                return Results.Forbid();
            }

            var email = identity.FindFirst("preferred_username")?.Value
                ?? identity.FindFirst("email")?.Value;
            var displayName = identity.FindFirst("name")?.Value;
            if (string.IsNullOrWhiteSpace(email) ||
                email.Length > 320 ||
                !System.Net.Mail.MailAddress.TryCreate(email, out _) ||
                string.IsNullOrWhiteSpace(displayName) ||
                displayName.Length > 200)
            {
                await audit.WriteAsync(null, "MicrosoftLoginFailed", "Missing required profile claims", cancellationToken);
                return Results.Forbid();
            }

            email = email.Trim();
            var normalizedEmail = email.ToUpperInvariant();
            var tenantKey = parsedTenantId.ToString("D");
            var objectKey = parsedObjectId.ToString("D");
            var user = await db.Users.SingleOrDefaultAsync(
                item => item.EntraTenantId == tenantKey && item.EntraObjectId == objectKey,
                cancellationToken);
            if (user is null)
            {
                user = await db.Users.SingleOrDefaultAsync(
                    item => item.NormalizedEmail == normalizedEmail,
                    cancellationToken);
                if (user is not null)
                {
                    if (user.EntraTenantId is not null || user.EntraObjectId is not null || user.Role != assignedRoles[0])
                    {
                        await audit.WriteAsync(null, "MicrosoftRegistrationRejected", "Email belongs to an account with a different identity or role", cancellationToken);
                        return Results.Conflict(new ApiError("This email is already linked to a different account. Contact a system administrator."));
                    }
                    if (!user.IsActive || (user.LockedUntilUtc is not null && user.LockedUntilUtc > DateTimeOffset.UtcNow))
                    {
                        await audit.WriteAsync(user.Id, "MicrosoftLoginFailed", "Inactive or locked account", cancellationToken);
                        return Results.Unauthorized();
                    }

                    user.EntraTenantId = tenantKey;
                    user.EntraObjectId = objectKey;
                    user.Email = email;
                    user.DisplayName = displayName.Trim();
                    try
                    {
                        await db.SaveChangesAsync(cancellationToken);
                    }
                    catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
                    {
                        await audit.WriteAsync(null, "MicrosoftRegistrationRejected", "Institution identity is already linked", cancellationToken);
                        return Results.Conflict(new ApiError("This institution identity is already linked to another account."));
                    }
                    await audit.WriteAsync(user.Id, "MicrosoftAccountLinked", "Matched institution identity to existing account", cancellationToken);
                }
                else
                {
                    user = new AppUser
                    {
                        Email = email,
                        NormalizedEmail = normalizedEmail,
                        DisplayName = displayName.Trim(),
                        Role = assignedRoles[0],
                        EntraTenantId = tenantKey,
                        EntraObjectId = objectKey
                    };
                    db.Users.Add(user);
                    try
                    {
                        await db.SaveChangesAsync(cancellationToken);
                    }
                    catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
                    {
                        await audit.WriteAsync(null, "MicrosoftRegistrationRejected", "Account already exists", cancellationToken);
                        return Results.Conflict(new ApiError("An account with this institution identity or email already exists."));
                    }
                    await audit.WriteAsync(user.Id, "MicrosoftAccountRegistered", $"role={user.Role}", cancellationToken);
                }
            }
            else
            {
                if (!user.IsActive || (user.LockedUntilUtc is not null && user.LockedUntilUtc > DateTimeOffset.UtcNow))
                {
                    await audit.WriteAsync(user.Id, "MicrosoftLoginFailed", "Inactive or locked account", cancellationToken);
                    return Results.Unauthorized();
                }

                if (await db.Users.AnyAsync(
                    item => item.Id != user.Id && item.NormalizedEmail == normalizedEmail,
                    cancellationToken))
                {
                    await audit.WriteAsync(user.Id, "MicrosoftLoginFailed", "Email is already linked to another account", cancellationToken);
                    return Results.Conflict(new ApiError("This email is already linked to another account. Contact a system administrator."));
                }

                var previousRole = user.Role;
                user.Email = email;
                user.NormalizedEmail = normalizedEmail;
                user.DisplayName = displayName.Trim();
                user.Role = assignedRoles[0];
                try
                {
                    await db.SaveChangesAsync(cancellationToken);
                }
                catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
                {
                    await audit.WriteAsync(user.Id, "MicrosoftLoginFailed", "Account identity or email conflict", cancellationToken);
                    return Results.Conflict(new ApiError("This institution identity or email is already linked to another account."));
                }
                if (!string.Equals(previousRole, user.Role, StringComparison.Ordinal))
                    await audit.WriteAsync(user.Id, "MicrosoftRoleSynchronized", $"role={user.Role}", cancellationToken);
            }

            await audit.WriteAsync(user.Id, "MicrosoftLoginSucceeded", cancellationToken: cancellationToken);
            return Results.Ok(CreateLoginResponse(user, DateTimeOffset.UtcNow, configuration));
        }).AllowAnonymous().RequireRateLimiting("login");

        group.MapPost("/users", async (
            CreateUserRequest request,
            TestingDbContext db,
            AuditWriter audit,
            ClaimsPrincipal principal,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Email) ||
                string.IsNullOrWhiteSpace(request.DisplayName) ||
                request.DisplayName.Trim().Length > 200 ||
                request.StudentId?.Trim().Length > 128)
                return Results.BadRequest(new ApiError("Provide a valid email, a display name up to 200 characters, and a student ID up to 128 characters."));
            if (!PasswordPolicy.IsValid(request.Password))
                return Results.BadRequest(new ApiError("Password must be at least 12 characters and include uppercase, lowercase, a number, and a symbol."));
            if (request.Role is not (Roles.Student or Roles.Teacher or Roles.TestAdministrator or Roles.SystemAdministrator))
                return Results.BadRequest(new ApiError("Invalid user role."));

            var email = request.Email.Trim();
            if (email.Length > 320 || !System.Net.Mail.MailAddress.TryCreate(email, out _))
                return Results.BadRequest(new ApiError("Enter a valid email address."));
            var normalizedEmail = email.ToUpperInvariant();
            if (await db.Users.AnyAsync(user => user.NormalizedEmail == normalizedEmail, cancellationToken))
                return Results.Conflict(new ApiError("An account with this email already exists."));

            var user = new AppUser
            {
                Email = email,
                NormalizedEmail = normalizedEmail,
                DisplayName = request.DisplayName.Trim(),
                StudentId = string.IsNullOrWhiteSpace(request.StudentId) ? null : request.StudentId.Trim(),
                PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.Password),
                Role = request.Role
            };
            db.Users.Add(user);
            try
            {
                await db.SaveChangesAsync(cancellationToken);
            }
            catch (DbUpdateException exception) when (exception.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                return Results.Conflict(new ApiError("An account with this email already exists."));
            }
            await audit.WriteAsync(GetUserId(principal), "UserCreated", user.Id.ToString(), cancellationToken);
            return Results.Created($"/api/auth/users/{user.Id}", new { user.Id, user.Email, user.DisplayName, user.Role });
        }).RequireAuthorization(policy => policy.RequireRole(Roles.SystemAdministrator));

        group.MapGet("/users/{userId:guid}", async (
            Guid userId,
            TestingDbContext db,
            CancellationToken cancellationToken) =>
        {
            var user = await db.Users
                .Where(item => item.Id == userId)
                .Select(item => new { item.Id, item.Email, item.DisplayName, item.StudentId, item.Role, item.IsActive, item.CreatedAtUtc })
                .SingleOrDefaultAsync(cancellationToken);
            if (user is null)
                return Results.NotFound(new ApiError("Account not found."));
            return Results.Ok(user);
        }).RequireAuthorization(policy => policy.RequireRole(Roles.SystemAdministrator));

        group.MapPost("/change-password", async (
            ChangePasswordRequest request,
            TestingDbContext db,
            AuditWriter audit,
            ClaimsPrincipal principal,
            CancellationToken cancellationToken) =>
        {
            var userId = GetUserId(principal);
            if (userId is null)
                return Results.Unauthorized();
            if (!PasswordPolicy.IsValid(request.NewPassword))
                return Results.BadRequest(new ApiError("Password must be at least 12 characters and include uppercase, lowercase, a number, and a symbol."));

            var user = await db.Users.FindAsync([userId.Value], cancellationToken);
            if (user is null || string.IsNullOrEmpty(request.CurrentPassword) ||
                Encoding.UTF8.GetByteCount(request.CurrentPassword) > 72 ||
                user.PasswordHash is null ||
                !BCrypt.Net.BCrypt.Verify(request.CurrentPassword, user.PasswordHash))
                return Results.BadRequest(new ApiError("Current password is incorrect."));

            user.PasswordHash = BCrypt.Net.BCrypt.HashPassword(request.NewPassword);
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(user.Id, "PasswordChanged", cancellationToken: cancellationToken);
            return Results.NoContent();
        }).RequireAuthorization();

        return endpoints;
    }

    internal static Guid? GetUserId(ClaimsPrincipal principal)
    {
        var value = principal.FindFirstValue(JwtRegisteredClaimNames.Sub);
        return Guid.TryParse(value, out var userId) ? userId : null;
    }

    private static LoginResponse CreateLoginResponse(AppUser user, DateTimeOffset now, IConfiguration configuration)
    {
        var expiresAt = now.AddHours(8);
        var claims = new[]
        {
            new Claim(JwtRegisteredClaimNames.Sub, user.Id.ToString()),
            new Claim(JwtRegisteredClaimNames.Email, user.Email),
            new Claim(ClaimTypes.Name, user.DisplayName),
            new Claim(ClaimTypes.Role, user.Role)
        };
        var key = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(configuration["Authentication:SigningKey"]!));
        var credentials = new SigningCredentials(key, SecurityAlgorithms.HmacSha256);
        var token = new JwtSecurityToken(
            issuer: configuration["Authentication:Issuer"],
            audience: configuration["Authentication:Audience"],
            claims: claims,
            expires: expiresAt.UtcDateTime,
            signingCredentials: credentials);
        return new LoginResponse(
            new JwtSecurityTokenHandler().WriteToken(token),
            expiresAt,
            user.DisplayName,
            user.Role);
    }
}

using System.Security.Claims;
using Microsoft.EntityFrameworkCore;
using StudentTesting.Api.Contracts;
using StudentTesting.Api.Data;
using StudentTesting.Api.Domain;
using StudentTesting.Api.Security;

namespace StudentTesting.Api.Endpoints;

public static class InviteEndpoints
{
    private static readonly string[] EditorRoles = [Roles.SystemAdministrator, Roles.TestAdministrator];

    public static IEndpointRouteBuilder MapInviteEndpoints(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/quizzes/{quizId:guid}/invites", async (
            Guid quizId,
            CreateInviteRequest request,
            TestingDbContext db,
            AuditWriter audit,
            ClaimsPrincipal principal,
            CancellationToken cancellationToken) =>
        {
            if (request.ValidForMinutes is < 1 or > 1440)
                return Results.BadRequest(new ApiError("Invitation expiry must be between 1 and 1440 minutes."));

            var quiz = await db.Quizzes.SingleOrDefaultAsync(
                item => item.Id == quizId && item.IsActive,
                cancellationToken);
            if (quiz is null)
                return Results.NotFound(new ApiError("Active test not found."));

            var createdByUserId = AuthEndpoints.GetUserId(principal);
            if (createdByUserId is null)
                return Results.Unauthorized();

            var token = InviteToken.Create();
            var invite = new QuizInvite
            {
                QuizId = quiz.Id,
                TokenHash = InviteToken.Hash(token),
                CreatedByUserId = createdByUserId.Value,
                CreatedAtUtc = DateTimeOffset.UtcNow,
                ExpiresAtUtc = DateTimeOffset.UtcNow.AddMinutes(request.ValidForMinutes)
            };
            db.QuizInvites.Add(invite);
            await db.SaveChangesAsync(cancellationToken);
            await audit.WriteAsync(createdByUserId, "QuizInviteCreated", $"{invite.Id}; quiz={quiz.Id}; expires={invite.ExpiresAtUtc:O}", cancellationToken);

            return Results.Created($"/api/invites/{invite.Id}", new InviteCreated(
                invite.Id,
                quiz.Id,
                quiz.Title,
                token,
                invite.ExpiresAtUtc));
        }).RequireAuthorization(policy => policy.RequireRole(EditorRoles));

        endpoints.MapPost("/api/invites/redeem", async (
            RedeemInviteRequest request,
            TestingDbContext db,
            AuditWriter audit,
            ClaimsPrincipal principal,
            CancellationToken cancellationToken) =>
        {
            if (string.IsNullOrWhiteSpace(request.Token) || request.Token.Length > 128)
                return Results.BadRequest(new ApiError("Enter a valid invitation token."));

            var userId = AuthEndpoints.GetUserId(principal);
            if (userId is null)
                return Results.Unauthorized();

            var now = DateTimeOffset.UtcNow;
            var tokenHash = InviteToken.Hash(request.Token.Trim());
            var invite = await db.QuizInvites
                .Where(item => item.TokenHash == tokenHash)
                .Join(db.Quizzes.Where(quiz => quiz.IsActive), item => item.QuizId, quiz => quiz.Id,
                    (item, quiz) => new { Invite = item, QuizTitle = quiz.Title })
                .SingleOrDefaultAsync(cancellationToken);
            if (invite is null)
                return Results.NotFound(new ApiError("Invitation is invalid or its test is no longer available."));

            var updated = await db.QuizInvites
                .Where(item =>
                    item.Id == invite.Invite.Id &&
                    item.RedeemedAtUtc == null &&
                    item.ExpiresAtUtc > now)
                .ExecuteUpdateAsync(setters => setters
                    .SetProperty(item => item.RedeemedByUserId, userId.Value)
                    .SetProperty(item => item.RedeemedAtUtc, now), cancellationToken);
            if (updated != 1)
            {
                await audit.WriteAsync(userId, "QuizInviteRejected", invite.Invite.Id.ToString(), cancellationToken);
                return Results.Conflict(new ApiError(
                    invite.Invite.ExpiresAtUtc <= now ? "This invitation has expired." : "This invitation has already been used."));
            }

            await audit.WriteAsync(userId, "QuizInviteRedeemed", $"{invite.Invite.Id}; quiz={invite.Invite.QuizId}", cancellationToken);
            return Results.Ok(new RedeemedInvite(invite.Invite.QuizId, invite.QuizTitle, invite.Invite.ExpiresAtUtc));
        }).RequireAuthorization(policy => policy.RequireRole(Roles.Student));

        return endpoints;
    }
}

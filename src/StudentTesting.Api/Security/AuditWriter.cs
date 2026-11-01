using StudentTesting.Api.Data;
using StudentTesting.Api.Domain;

namespace StudentTesting.Api.Security;

public sealed class AuditWriter(TestingDbContext db)
{
    public async Task WriteAsync(Guid? userId, string eventType, string? details = null, CancellationToken cancellationToken = default)
    {
        db.AuditEvents.Add(new AuditEvent
        {
            UserId = userId,
            EventType = eventType,
            Details = details
        });
        await db.SaveChangesAsync(cancellationToken);
    }
}

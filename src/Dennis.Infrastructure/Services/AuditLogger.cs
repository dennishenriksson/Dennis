using Dennis.Core.Abstractions;
using Dennis.Core.Entities;
using Dennis.Infrastructure.Data;
using Microsoft.Extensions.Logging;

namespace Dennis.Infrastructure.Services;

/// <summary>Persists audit events to the portal schema.</summary>
public class AuditLogger(DennisDbContext dbContext, ILogger<AuditLogger> logger) : IAuditLogger
{
    public async Task LogAsync(string category, string action, string? userId = null, string? targetId = null,
        string? details = null, CancellationToken cancellationToken = default)
    {
        try
        {
            dbContext.AuditEvents.Add(new AuditEvent
            {
                Category = category,
                Action = action,
                UserId = userId,
                TargetId = targetId,
                Details = details,
                OccurredAtUtc = DateTime.UtcNow,
            });
            await dbContext.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            // Auditing must never break the main operation.
            logger.LogError(ex, "Failed to write audit event {Category}/{Action}", category, action);
        }
    }
}

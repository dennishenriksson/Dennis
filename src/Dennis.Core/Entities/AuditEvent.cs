namespace Dennis.Core.Entities;

/// <summary>Security-relevant audit event. Never contains secrets or conversation content.</summary>
public class AuditEvent
{
    public long Id { get; set; }

    public DateTime OccurredAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>Acting user id, when known.</summary>
    public string? UserId { get; set; }

    /// <summary>Event category (e.g. "auth", "admin", "familyai").</summary>
    public required string Category { get; set; }

    /// <summary>Action name (e.g. "login-succeeded", "user-invited").</summary>
    public required string Action { get; set; }

    /// <summary>Optional non-sensitive target identifier.</summary>
    public string? TargetId { get; set; }

    /// <summary>Optional non-sensitive details.</summary>
    public string? Details { get; set; }
}

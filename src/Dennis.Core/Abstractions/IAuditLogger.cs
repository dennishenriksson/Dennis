namespace Dennis.Core.Abstractions;

/// <summary>Writes security-relevant audit events. Never pass secrets or conversation content.</summary>
public interface IAuditLogger
{
    Task LogAsync(string category, string action, string? userId = null, string? targetId = null,
        string? details = null, CancellationToken cancellationToken = default);
}

namespace Dennis.Core.Entities;

/// <summary>
/// A single-use, time-limited invitation. Only the SHA-256 hash of the token is stored;
/// the raw token exists only in the emailed link.
/// </summary>
public class Invitation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required string Email { get; set; }

    public required string DisplayName { get; set; }

    /// <summary>SHA-256 hash (Base64) of the invitation token.</summary>
    public required string TokenHash { get; set; }

    /// <summary>Comma-separated application keys granted upon acceptance.</summary>
    public string ApplicationKeys { get; set; } = string.Empty;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime ExpiresAtUtc { get; set; }

    public DateTime? ConsumedAtUtc { get; set; }

    public string? CreatedByUserId { get; set; }

    public bool IsConsumed => ConsumedAtUtc is not null;

    public bool IsExpired(DateTime nowUtc) => nowUtc >= ExpiresAtUtc;
}

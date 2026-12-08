namespace Dennis.Core.Entities;

/// <summary>A user's processed profile picture (square, re-encoded, metadata stripped).</summary>
public class UserAvatar
{
    public required string UserId { get; set; }

    public required string ContentType { get; set; }

    public required byte[] Data { get; set; }

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;
}

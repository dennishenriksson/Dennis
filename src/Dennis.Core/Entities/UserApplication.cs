namespace Dennis.Core.Entities;

/// <summary>Grants a user access to a portal application.</summary>
public class UserApplication
{
    public required string UserId { get; set; }

    public int ApplicationId { get; set; }

    public PortalApplication? Application { get; set; }

    public DateTime GrantedAtUtc { get; set; } = DateTime.UtcNow;

    /// <summary>User id of the administrator who granted access.</summary>
    public string? GrantedByUserId { get; set; }
}

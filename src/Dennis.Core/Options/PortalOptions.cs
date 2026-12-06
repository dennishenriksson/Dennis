namespace Dennis.Core.Options;

/// <summary>Portal-wide configuration ("Portal" section).</summary>
public class PortalOptions
{
    public const string SectionName = "Portal";

    /// <summary>The single portal owner's email address. Required in production.</summary>
    public string OwnerEmail { get; set; } = string.Empty;

    /// <summary>
    /// Optional bootstrap password for the owner account. Only applied when the owner
    /// account has no password yet. Supply via user-secrets or environment variables only.
    /// </summary>
    public string? OwnerBootstrapPassword { get; set; }

    /// <summary>Trusted public base URL used to generate email links. Required in production.</summary>
    public string PublicBaseUrl { get; set; } = string.Empty;

    /// <summary>Invitation link lifetime.</summary>
    public int InvitationLifetimeHours { get; set; } = 72;

    /// <summary>Sliding expiration for persistent ("remember me") logins.</summary>
    public int PersistentLoginDays { get; set; } = 90;
}

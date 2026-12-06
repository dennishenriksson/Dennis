using Microsoft.AspNetCore.Identity;

namespace Dennis.Infrastructure.Identity;

/// <summary>Dennis portal user.</summary>
public class ApplicationUser : IdentityUser
{
    public string DisplayName { get; set; } = string.Empty;

    /// <summary>
    /// True only for the single bootstrapped portal owner. Never settable through the UI;
    /// authorization additionally verifies the configured owner email.
    /// </summary>
    public bool IsOwner { get; set; }

    /// <summary>Disabled users cannot sign in and lose access immediately via security stamp validation.</summary>
    public bool IsDisabled { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime? LastLoginAtUtc { get; set; }
}

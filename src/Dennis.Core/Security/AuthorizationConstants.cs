namespace Dennis.Core.Security;

/// <summary>Central authorization constants.</summary>
public static class AuthorizationConstants
{
    /// <summary>Policy requiring the single verified portal owner.</summary>
    public const string PortalOwnerPolicy = "PortalOwner";

    /// <summary>Prefix for per-application access policies ("AppAccess:family-ai").</summary>
    public const string AppAccessPolicyPrefix = "AppAccess:";

    /// <summary>Claim type carrying the owner flag, backed by the database on every validation.</summary>
    public const string OwnerClaimType = "dennis:owner";

    public static string AppAccessPolicy(string applicationKey) => AppAccessPolicyPrefix + applicationKey;
}

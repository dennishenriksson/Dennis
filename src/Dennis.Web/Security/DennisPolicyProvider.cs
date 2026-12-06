using Dennis.Core.Security;
using Microsoft.AspNetCore.Authorization;

namespace Dennis.Web.Security;

/// <summary>Requirement for per-application access ("AppAccess:&lt;key&gt;" policies).</summary>
public class AppAccessRequirement(string applicationKey) : IAuthorizationRequirement
{
    public string ApplicationKey { get; } = applicationKey;
}

/// <summary>
/// Supplies dynamic "AppAccess:*" policies and the static portal policies.
/// </summary>
public class DennisPolicyProvider(
    Microsoft.Extensions.Options.IOptions<AuthorizationOptions> options) : IAuthorizationPolicyProvider
{
    private readonly DefaultAuthorizationPolicyProvider _fallback = new(options);

    public Task<AuthorizationPolicy> GetDefaultPolicyAsync() => _fallback.GetDefaultPolicyAsync();

    public Task<AuthorizationPolicy?> GetFallbackPolicyAsync() => _fallback.GetFallbackPolicyAsync();

    public async Task<AuthorizationPolicy?> GetPolicyAsync(string policyName)
    {
        if (policyName.StartsWith(AuthorizationConstants.AppAccessPolicyPrefix, StringComparison.Ordinal))
        {
            var key = policyName[AuthorizationConstants.AppAccessPolicyPrefix.Length..];
            return new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .AddRequirements(new AppAccessRequirement(key))
                .Build();
        }

        return await _fallback.GetPolicyAsync(policyName);
    }
}

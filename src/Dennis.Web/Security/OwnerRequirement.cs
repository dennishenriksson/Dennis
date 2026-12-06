using System.Security.Claims;
using Dennis.Core.Options;
using Dennis.Core.Security;
using Microsoft.AspNetCore.Authorization;
using Microsoft.Extensions.Options;

namespace Dennis.Web.Security;

public class OwnerRequirement : IAuthorizationRequirement;

/// <summary>
/// The portal owner policy: requires the server-issued owner claim AND the configured owner
/// email. Both facts originate server-side; client data can never produce ownership.
/// </summary>
public class OwnerRequirementHandler(IOptions<PortalOptions> portalOptions)
    : AuthorizationHandler<OwnerRequirement>
{
    protected override Task HandleRequirementAsync(AuthorizationHandlerContext context,
        OwnerRequirement requirement)
    {
        var ownerEmail = portalOptions.Value.OwnerEmail;
        if (string.IsNullOrWhiteSpace(ownerEmail))
        {
            return Task.CompletedTask;
        }

        var hasOwnerClaim = context.User.HasClaim(AuthorizationConstants.OwnerClaimType, "true");
        var email = context.User.FindFirstValue(ClaimTypes.Email);
        if (hasOwnerClaim && string.Equals(email, ownerEmail, StringComparison.OrdinalIgnoreCase))
        {
            context.Succeed(requirement);
        }

        return Task.CompletedTask;
    }
}

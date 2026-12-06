using System.Security.Claims;
using Dennis.Core.Security;
using Dennis.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Dennis.Web.Security;

/// <summary>
/// Adds Dennis claims to the principal. Claims refresh automatically on security stamp
/// validation, so revoking ownership or disabling an account propagates quickly.
/// </summary>
public class DennisClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    IOptions<IdentityOptions> optionsAccessor)
    : UserClaimsPrincipalFactory<ApplicationUser>(userManager, optionsAccessor)
{
    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim("dennis:displayname", user.DisplayName));
        identity.AddClaim(new Claim(AuthorizationConstants.OwnerClaimType, user.IsOwner ? "true" : "false"));
        if (!identity.HasClaim(c => c.Type == ClaimTypes.Email) && user.Email is not null)
        {
            identity.AddClaim(new Claim(ClaimTypes.Email, user.Email));
        }

        return identity;
    }
}

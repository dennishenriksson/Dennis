using System.Security.Claims;
using Dennis.Core.Security;
using Dennis.Infrastructure.Identity;
using Dennis.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;

namespace Dennis.Web.Security;

/// <summary>
/// Adds Dennis claims to the principal. Claims refresh automatically on security stamp
/// validation, so revoking ownership or disabling an account propagates quickly.
/// </summary>
public class DennisClaimsPrincipalFactory(
    UserManager<ApplicationUser> userManager,
    IOptions<IdentityOptions> optionsAccessor,
    UserAvatarService avatarService)
    : UserClaimsPrincipalFactory<ApplicationUser>(userManager, optionsAccessor)
{
    public const string AvatarVersionClaimType = "dennis:avatar";

    protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
    {
        var identity = await base.GenerateClaimsAsync(user);
        identity.AddClaim(new Claim("dennis:displayname", user.DisplayName));
        identity.AddClaim(new Claim(AuthorizationConstants.OwnerClaimType, user.IsOwner ? "true" : "false"));
        if (await avatarService.GetVersionAsync(user.Id) is long avatarVersion)
        {
            identity.AddClaim(new Claim(AvatarVersionClaimType,
                avatarVersion.ToString(System.Globalization.CultureInfo.InvariantCulture)));
        }
        if (!identity.HasClaim(c => c.Type == ClaimTypes.Email) && user.Email is not null)
        {
            identity.AddClaim(new Claim(ClaimTypes.Email, user.Email));
        }

        return identity;
    }
}

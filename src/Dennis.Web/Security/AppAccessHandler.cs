using System.Security.Claims;
using Dennis.Infrastructure.Services;
using Microsoft.AspNetCore.Authorization;

namespace Dennis.Web.Security;

/// <summary>
/// Authorizes application access against the database on every evaluation.
/// Hiding UI is never authorization: this handler protects pages and APIs alike.
/// </summary>
public class AppAccessHandler(ApplicationAccessService accessService)
    : AuthorizationHandler<AppAccessRequirement>
{
    protected override async Task HandleRequirementAsync(AuthorizationHandlerContext context,
        AppAccessRequirement requirement)
    {
        var userId = context.User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrEmpty(userId))
        {
            return;
        }

        if (await accessService.HasAccessAsync(userId, requirement.ApplicationKey))
        {
            context.Succeed(requirement);
        }
    }
}

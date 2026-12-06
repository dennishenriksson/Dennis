using System.Security.Claims;
using Dennis.Core.Entities;
using Dennis.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Dennis.Web.Pages;

public class IndexModel(ApplicationAccessService accessService) : PageModel
{
    public IReadOnlyList<PortalApplication> Applications { get; private set; } = [];

    public string DisplayName { get; private set; } = string.Empty;

    public async Task OnGetAsync(CancellationToken ct)
    {
        DisplayName = User.FindFirstValue("dennis:displayname") ?? "";
        var userId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        Applications = await accessService.GetAccessibleApplicationsAsync(userId, ct);
    }
}

using Dennis.Core.Entities;
using Dennis.Infrastructure.Data;
using Dennis.Infrastructure.Identity;
using Dennis.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Dennis.Web.Pages.Admin.Users;

public class IndexModel(DennisDbContext dbContext, UserAvatarService avatarService) : PageModel
{
    public record UserRow(ApplicationUser User, List<string> ApplicationNames, bool HasPendingInvitation, long? AvatarVersion = null);

    public IReadOnlyList<UserRow> Users { get; private set; } = [];

    public IReadOnlyList<Invitation> PendingInvitations { get; private set; } = [];

    [Microsoft.AspNetCore.Mvc.TempData]
    public string? StatusMessage { get; set; }

    public async Task OnGetAsync(CancellationToken ct)
    {
        var users = await dbContext.Users.AsNoTracking()
            .OrderByDescending(u => u.IsOwner).ThenBy(u => u.DisplayName)
            .ToListAsync(ct);

        var assignments = await dbContext.UserApplications.AsNoTracking()
            .Include(ua => ua.Application)
            .ToListAsync(ct);

        PendingInvitations = await dbContext.Invitations.AsNoTracking()
            .Where(i => i.ConsumedAtUtc == null && i.ExpiresAtUtc > DateTime.UtcNow)
            .OrderByDescending(i => i.CreatedAtUtc)
            .ToListAsync(ct);

        var avatarVersions = await avatarService.GetVersionsAsync(ct);

        Users = users.Select(u => new UserRow(
            u,
            assignments.Where(a => a.UserId == u.Id && a.Application is not null)
                .Select(a => a.Application!.Name).OrderBy(n => n).ToList(),
            false,
            avatarVersions.TryGetValue(u.Id, out var version) ? version : null)).ToList();
    }
}

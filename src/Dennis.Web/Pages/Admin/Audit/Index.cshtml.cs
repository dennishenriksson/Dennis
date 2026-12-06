using Dennis.Core.Entities;
using Dennis.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Dennis.Web.Pages.Admin.Audit;

public class IndexModel(DennisDbContext dbContext) : PageModel
{
    public IReadOnlyList<AuditEvent> Events { get; private set; } = [];

    public Dictionary<string, string> UserNames { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        Events = await dbContext.AuditEvents.AsNoTracking()
            .OrderByDescending(e => e.OccurredAtUtc)
            .Take(200)
            .ToListAsync(ct);

        var userIds = Events.SelectMany(e => new[] { e.UserId, e.TargetId })
            .Where(id => id is not null)
            .Distinct()
            .ToList();
        UserNames = await dbContext.Users.AsNoTracking()
            .Where(u => userIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => u.DisplayName, ct);
    }

    public string ResolveName(string? id) =>
        id is null ? "–" : UserNames.TryGetValue(id, out var name) ? name : id;
}

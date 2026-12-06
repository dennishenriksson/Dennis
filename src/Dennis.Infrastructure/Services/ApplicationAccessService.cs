using Dennis.Core.Entities;
using Dennis.Infrastructure.Data;
using Dennis.Infrastructure.Identity;
using Microsoft.EntityFrameworkCore;

namespace Dennis.Infrastructure.Services;

/// <summary>
/// Server-side application access decisions. The owner has access to every enabled
/// application; everyone else needs an explicit assignment.
/// </summary>
public class ApplicationAccessService(DennisDbContext dbContext)
{
    public async Task<bool> HasAccessAsync(string userId, string applicationKey, CancellationToken ct = default)
    {
        var user = await dbContext.Users.AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null || user.IsDisabled)
        {
            return false;
        }

        var app = await dbContext.Applications.AsNoTracking()
            .SingleOrDefaultAsync(a => a.Key == applicationKey, ct);
        if (app is null || !app.IsEnabled)
        {
            return false;
        }

        if (user.IsOwner)
        {
            return true;
        }

        return await dbContext.UserApplications.AsNoTracking()
            .AnyAsync(ua => ua.UserId == userId && ua.ApplicationId == app.Id, ct);
    }

    /// <summary>Enabled applications the user may launch, ordered for the dashboard.</summary>
    public async Task<IReadOnlyList<PortalApplication>> GetAccessibleApplicationsAsync(string userId,
        CancellationToken ct = default)
    {
        var user = await dbContext.Users.AsNoTracking().SingleOrDefaultAsync(u => u.Id == userId, ct);
        if (user is null || user.IsDisabled)
        {
            return [];
        }

        IQueryable<PortalApplication> query = dbContext.Applications.AsNoTracking().Where(a => a.IsEnabled);
        if (!user.IsOwner)
        {
            query = query.Where(a => a.UserAssignments.Any(ua => ua.UserId == userId));
        }

        return await query.OrderBy(a => a.DisplayOrder).ThenBy(a => a.Name).ToListAsync(ct);
    }

    public async Task GrantAsync(string userId, string applicationKey, string grantedByUserId,
        CancellationToken ct = default)
    {
        var app = await dbContext.Applications.SingleOrDefaultAsync(a => a.Key == applicationKey, ct)
            ?? throw new InvalidOperationException($"Unknown application '{applicationKey}'.");

        var exists = await dbContext.UserApplications
            .AnyAsync(ua => ua.UserId == userId && ua.ApplicationId == app.Id, ct);
        if (!exists)
        {
            dbContext.UserApplications.Add(new UserApplication
            {
                UserId = userId,
                ApplicationId = app.Id,
                GrantedByUserId = grantedByUserId,
            });
            await dbContext.SaveChangesAsync(ct);
        }
    }

    public async Task RevokeAsync(string userId, string applicationKey, CancellationToken ct = default)
    {
        var app = await dbContext.Applications.SingleOrDefaultAsync(a => a.Key == applicationKey, ct);
        if (app is null)
        {
            return;
        }

        var assignment = await dbContext.UserApplications
            .SingleOrDefaultAsync(ua => ua.UserId == userId && ua.ApplicationId == app.Id, ct);
        if (assignment is not null)
        {
            dbContext.UserApplications.Remove(assignment);
            await dbContext.SaveChangesAsync(ct);
        }
    }
}

using Dennis.Core.Entities;
using Dennis.Core.Modules;
using Dennis.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;

namespace Dennis.Web.Services;

/// <summary>Synchronizes registered module metadata into the portal application catalog.</summary>
public static class ModuleCatalogSynchronizer
{
    public static async Task SynchronizeAsync(DennisDbContext dbContext, IEnumerable<IDennisModule> modules,
        CancellationToken ct = default)
    {
        foreach (var module in modules)
        {
            var existing = await dbContext.Applications.SingleOrDefaultAsync(a => a.Key == module.Key, ct);
            if (existing is null)
            {
                dbContext.Applications.Add(new PortalApplication
                {
                    Key = module.Key,
                    Name = module.Name,
                    Description = module.Description,
                    Icon = module.Icon,
                    Route = module.Route,
                    DisplayOrder = module.DisplayOrder,
                    IsEnabled = true,
                });
            }
            else
            {
                // Metadata follows the module; the enabled flag is owner-controlled.
                existing.Name = module.Name;
                existing.Description = module.Description;
                existing.Icon = module.Icon;
                existing.Route = module.Route;
                existing.DisplayOrder = module.DisplayOrder;
            }
        }

        await dbContext.SaveChangesAsync(ct);
    }
}

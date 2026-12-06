using Dennis.Modules.FamilyAI.Data;
using Dennis.Modules.FamilyAI.Entities;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Dennis.Modules.FamilyAI.Areas.FamilyAI.Pages.Personalities;

public class IndexModel(FamilyAiDbContext dbContext) : PageModel
{
    public IReadOnlyList<AiPersonality> Personalities { get; private set; } = [];

    public async Task OnGetAsync(CancellationToken ct)
    {
        Personalities = await dbContext.Personalities.AsNoTracking()
            .OrderBy(p => p.DisplayOrder).ThenBy(p => p.Name)
            .ToListAsync(ct);
    }

    public async Task<IActionResult> OnPostToggleAsync(Guid id, CancellationToken ct)
    {
        var personality = await dbContext.Personalities.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (personality is not null)
        {
            personality.IsEnabled = !personality.IsEnabled;
            await dbContext.SaveChangesAsync(ct);
        }

        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostDeleteAsync(Guid id, CancellationToken ct)
    {
        var personality = await dbContext.Personalities.SingleOrDefaultAsync(p => p.Id == id, ct);
        if (personality is not null)
        {
            dbContext.Personalities.Remove(personality);
            await dbContext.SaveChangesAsync(ct);
        }

        return RedirectToPage();
    }
}

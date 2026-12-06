using Dennis.Core.Options;
using Dennis.Modules.FamilyAI.Data;
using Dennis.Modules.FamilyAI.Entities;
using Dennis.Modules.FamilyAI.Services;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dennis.Modules.FamilyAI.Areas.FamilyAI.Pages;

public class IndexModel(
    FamilyAiDbContext dbContext,
    IChatProvider chatProvider,
    Dennis.Core.Abstractions.IElevenLabsClient elevenLabs,
    IOptions<ElevenLabsOptions> elevenLabsOptions,
    IAntiforgery antiforgery) : PageModel
{
    public IReadOnlyList<AiPersonality> Personalities { get; private set; } = [];

    public bool ChatAvailable { get; private set; }

    public string ChatProviderName { get; private set; } = string.Empty;

    public bool ChatIsMock { get; private set; }

    public bool TtsAvailable { get; private set; }

    public bool LiveAvailable { get; private set; }

    public string RequestToken { get; private set; } = string.Empty;

    public bool IsOwner => User.HasClaim(Dennis.Core.Security.AuthorizationConstants.OwnerClaimType, "true");

    public async Task OnGetAsync(CancellationToken ct)
    {
        Personalities = await dbContext.Personalities.AsNoTracking()
            .Where(p => p.IsEnabled)
            .OrderBy(p => p.DisplayOrder).ThenBy(p => p.Name)
            .ToListAsync(ct);

        ChatAvailable = chatProvider.IsAvailable;
        ChatProviderName = chatProvider.ProviderName;
        ChatIsMock = chatProvider is MockChatProvider;
        TtsAvailable = elevenLabs.IsConfigured;
        LiveAvailable = elevenLabs.IsConfigured && elevenLabsOptions.Value.LiveConversationsEnabled;
        RequestToken = antiforgery.GetAndStoreTokens(HttpContext).RequestToken ?? string.Empty;
    }
}

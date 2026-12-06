using System.ComponentModel.DataAnnotations;
using Dennis.Core.Abstractions;
using Dennis.Core.Options;
using Dennis.Modules.FamilyAI.Data;
using Dennis.Modules.FamilyAI.Entities;
using Dennis.Modules.FamilyAI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dennis.Modules.FamilyAI.Areas.FamilyAI.Pages.Personalities;

public class EditModel(
    FamilyAiDbContext dbContext,
    IElevenLabsClient elevenLabs,
    IOptions<UsageLimitOptions> usageLimits,
    IAuditLogger audit,
    ILogger<EditModel> logger) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public Guid? Id { get; private set; }

    public IReadOnlyList<ElevenLabsVoice> AvailableVoices { get; private set; } = [];

    public bool VoicesAvailable { get; private set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Ange ett namn.")]
        [MaxLength(128)]
        public string Name { get; set; } = string.Empty;

        [MaxLength(3)]
        public string Initials { get; set; } = string.Empty;

        [MaxLength(16)]
        public string AvatarColor { get; set; } = "#c96f4a";

        [MaxLength(1024)]
        public string Description { get; set; } = string.Empty;

        [MaxLength(4000)]
        public string Instructions { get; set; } = string.Empty;

        [MaxLength(1024)]
        public string SpeakingStyle { get; set; } = string.Empty;

        [MaxLength(1024)]
        public string Interests { get; set; } = string.Empty;

        [MaxLength(1024)]
        public string Humor { get; set; } = string.Empty;

        [MaxLength(2048)]
        public string TypicalPhrases { get; set; } = string.Empty;

        [MaxLength(16)]
        public string PreferredLanguage { get; set; } = "sv";

        [MaxLength(64)]
        public string? ElevenLabsVoiceId { get; set; }

        [MaxLength(64)]
        public string? ElevenLabsAgentId { get; set; }

        /// <summary>Let the portal create and update the live agent in ElevenLabs.</summary>
        public bool ManageAgent { get; set; } = true;

        public bool IsEnabled { get; set; } = true;

        public int DisplayOrder { get; set; }

        public bool VoiceIsRealPerson { get; set; }

        [MaxLength(1024)]
        public string? VoiceConsentNote { get; set; }
    }

    public async Task<IActionResult> OnGetAsync(Guid? id, CancellationToken ct)
    {
        Id = id;
        if (id is not null)
        {
            var personality = await dbContext.Personalities.AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == id, ct);
            if (personality is null)
            {
                return NotFound();
            }

            Input = new InputModel
            {
                Name = personality.Name,
                Initials = personality.Initials,
                AvatarColor = personality.AvatarColor,
                Description = personality.Description,
                Instructions = personality.Instructions,
                SpeakingStyle = personality.SpeakingStyle,
                Interests = personality.Interests,
                Humor = personality.Humor,
                TypicalPhrases = personality.TypicalPhrases,
                PreferredLanguage = personality.PreferredLanguage,
                ElevenLabsVoiceId = personality.ElevenLabsVoiceId,
                ElevenLabsAgentId = personality.ElevenLabsAgentId,
                // Existing manually configured agents stay manual until the owner opts in.
                ManageAgent = personality.ElevenLabsAgentManaged || personality.ElevenLabsAgentId is null,
                IsEnabled = personality.IsEnabled,
                DisplayOrder = personality.DisplayOrder,
                VoiceIsRealPerson = personality.VoiceIsRealPerson,
                VoiceConsentNote = personality.VoiceConsentNote,
            };
        }

        await LoadVoicesAsync(ct);
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(Guid? id, CancellationToken ct)
    {
        Id = id;
        if (Input.VoiceIsRealPerson && string.IsNullOrWhiteSpace(Input.VoiceConsentNote))
        {
            ModelState.AddModelError("Input.VoiceConsentNote",
                "Ange hur samtycket har dokumenterats för en verklig persons röst.");
        }

        if (!ModelState.IsValid)
        {
            await LoadVoicesAsync(ct);
            return Page();
        }

        AiPersonality personality;
        if (id is not null)
        {
            var existing = await dbContext.Personalities.SingleOrDefaultAsync(p => p.Id == id, ct);
            if (existing is null)
            {
                return NotFound();
            }

            personality = existing;
        }
        else
        {
            personality = new AiPersonality { Name = Input.Name };
            dbContext.Personalities.Add(personality);
        }

        personality.Name = Input.Name.Trim();
        personality.Initials = Input.Initials.Trim().ToUpperInvariant();
        personality.AvatarColor = Input.AvatarColor.Trim();
        personality.Description = Input.Description.Trim();
        personality.Instructions = Input.Instructions.Trim();
        personality.SpeakingStyle = Input.SpeakingStyle.Trim();
        personality.Interests = Input.Interests.Trim();
        personality.Humor = Input.Humor.Trim();
        personality.TypicalPhrases = Input.TypicalPhrases.Trim();
        personality.PreferredLanguage = Input.PreferredLanguage.Trim();
        personality.ElevenLabsVoiceId = NullIfEmpty(Input.ElevenLabsVoiceId);
        if (!Input.ManageAgent)
        {
            personality.ElevenLabsAgentId = NullIfEmpty(Input.ElevenLabsAgentId);
        }
        else if (!personality.ElevenLabsAgentManaged)
        {
            // Taking over a manual agent id: update that agent in place.
            personality.ElevenLabsAgentId = NullIfEmpty(Input.ElevenLabsAgentId) ?? personality.ElevenLabsAgentId;
        }

        personality.ElevenLabsAgentManaged = Input.ManageAgent;
        personality.IsEnabled = Input.IsEnabled;
        personality.DisplayOrder = Input.DisplayOrder;
        personality.VoiceIsRealPerson = Input.VoiceIsRealPerson;
        personality.VoiceConsentNote = NullIfEmpty(Input.VoiceConsentNote);

        await dbContext.SaveChangesAsync(ct);

        if (personality.ElevenLabsAgentManaged)
        {
            TempData["StatusMessage"] = await SyncAgentAsync(personality, ct);
        }

        return RedirectToPage("Index");
    }

    private async Task<string> SyncAgentAsync(AiPersonality personality, CancellationToken ct)
    {
        if (!elevenLabs.IsConfigured)
        {
            return $"{personality.Name} sparades. Live-agenten skapas när ElevenLabs är anslutet.";
        }

        if (personality.ElevenLabsVoiceId is null)
        {
            return $"{personality.Name} sparades. Välj en röst för att skapa live-agenten.";
        }

        try
        {
            var definition = new ElevenLabsAgentDefinition(
                Name: $"dennis – {personality.Name}",
                Prompt: PersonalityPromptBuilder.Build(personality, forVoice: true),
                FirstMessage: PersonalityPromptBuilder.FirstMessage(personality),
                Language: personality.PreferredLanguage,
                VoiceId: personality.ElevenLabsVoiceId,
                MaxDurationSeconds: usageLimits.Value.MaxLiveSessionSeconds);
            var agentId = await elevenLabs.UpsertAgentAsync(definition, personality.ElevenLabsAgentId, ct);
            if (agentId != personality.ElevenLabsAgentId)
            {
                personality.ElevenLabsAgentId = agentId;
                await dbContext.SaveChangesAsync(ct);
            }

            await audit.LogAsync("familyai", "agent-synced", User.FindFirst(
                System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, personality.Id.ToString(),
                cancellationToken: ct);
            return $"{personality.Name} sparades och live-agenten är uppdaterad i ElevenLabs.";
        }
        catch (Exception ex) when (ex is HttpRequestException
                                   || (ex is TaskCanceledException && !ct.IsCancellationRequested))
        {
            logger.LogWarning(ex, "Agent sync failed for personality {PersonalityId}", personality.Id);
            var reason = ex is HttpRequestException ? ex.Message : "ElevenLabs svarade inte i tid.";
            return $"{personality.Name} sparades, men live-agenten kunde inte uppdateras: {reason}";
        }
    }

    private async Task LoadVoicesAsync(CancellationToken ct)
    {
        if (!elevenLabs.IsConfigured)
        {
            VoicesAvailable = false;
            return;
        }

        try
        {
            AvailableVoices = await elevenLabs.GetVoicesAsync(ct);
            VoicesAvailable = true;
        }
        catch
        {
            VoicesAvailable = false;
        }
    }

    private static string? NullIfEmpty(string? value) =>
        string.IsNullOrWhiteSpace(value) ? null : value.Trim();
}

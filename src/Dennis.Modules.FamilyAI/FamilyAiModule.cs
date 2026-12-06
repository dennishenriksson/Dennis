using System.Security.Claims;
using Dennis.Core.Abstractions;
using Dennis.Core.Modules;
using Dennis.Core.Options;
using Dennis.Core.Security;
using Dennis.Modules.FamilyAI.Data;
using Dennis.Modules.FamilyAI.Entities;
using Dennis.Modules.FamilyAI.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace Dennis.Modules.FamilyAI;

/// <summary>Family AI — AI personality and voice conversations (adults only).</summary>
public class FamilyAiModule : IDennisModule
{
    public const string ModuleKey = "family-ai";

    public string Key => ModuleKey;

    public string Name => "Family AI";

    public string Description => "AI-personligheter med röstsamtal – privata konversationer för familjens vuxna.";

    public string Icon => "sparkles";

    public string Route => "/apps/family-ai";

    public int DisplayOrder => 10;

    public void ConfigureServices(IServiceCollection services)
    {
        services.AddDbContext<FamilyAiDbContext>((provider, options) =>
        {
            var configuration = provider.GetRequiredService<IConfiguration>();
            options.UseSqlServer(configuration.GetConnectionString("DefaultConnection")!);
        });

        services.AddScoped<ConversationService>();
        services.AddSingleton<UsageTracker>();

        services.AddOptions<FamilyAiChatOptions>().BindConfiguration(FamilyAiChatOptions.SectionName);
        services.AddHttpClient<OpenAiChatProvider>((provider, client) =>
        {
            var chat = provider.GetRequiredService<IOptions<FamilyAiChatOptions>>().Value;
            client.BaseAddress = new Uri(chat.BaseUrl.TrimEnd('/') + "/");
            client.Timeout = TimeSpan.FromSeconds(chat.TimeoutSeconds);
            if (!string.IsNullOrWhiteSpace(chat.ApiKey))
            {
                client.DefaultRequestHeaders.Authorization =
                    new System.Net.Http.Headers.AuthenticationHeaderValue("Bearer", chat.ApiKey);
            }
        });

        services.AddScoped<IChatProvider>(provider => SelectChatProvider(
            provider.GetRequiredService<IHostEnvironment>(),
            provider.GetRequiredService<IConfiguration>(),
            provider.GetRequiredService<IOptions<FamilyAiChatOptions>>().Value) switch
        {
            ChatProviderKind.OpenAi => provider.GetRequiredService<OpenAiChatProvider>(),
            ChatProviderKind.Mock => new MockChatProvider(),
            _ => new UnavailableChatProvider(),
        });
    }

    public enum ChatProviderKind
    {
        Unavailable,
        Mock,
        OpenAi,
    }

    /// <summary>
    /// A configured real provider always wins. The mock is restricted to Development and
    /// automated tests (FamilyAI:UseMockChat) and can never be enabled in Production, so
    /// production never shows fabricated responses.
    /// </summary>
    public static ChatProviderKind SelectChatProvider(IHostEnvironment environment, IConfiguration configuration,
        FamilyAiChatOptions chatOptions)
    {
        if (chatOptions.IsConfigured)
        {
            return ChatProviderKind.OpenAi;
        }

        var useMock = environment.IsDevelopment()
                      || (!environment.IsProduction() && configuration.GetValue<bool>("FamilyAI:UseMockChat"));
        return useMock ? ChatProviderKind.Mock : ChatProviderKind.Unavailable;
    }

    public void ConfigureRazorPages(RazorPagesOptions options)
    {
        var policy = AuthorizationConstants.AppAccessPolicy(ModuleKey);
        options.Conventions.AuthorizeAreaFolder("FamilyAI", "/", policy);
        options.Conventions.AuthorizeAreaFolder("FamilyAI", "/Personalities", AuthorizationConstants.PortalOwnerPolicy);

        options.Conventions.AddAreaPageRoute("FamilyAI", "/Index", "apps/family-ai");
        options.Conventions.AddAreaPageRoute("FamilyAI", "/Personalities/Index", "apps/family-ai/personalities");
        options.Conventions.AddAreaPageRoute("FamilyAI", "/Personalities/Edit", "apps/family-ai/personalities/edit/{id?}");
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var policy = AuthorizationConstants.AppAccessPolicy(ModuleKey);
        var api = endpoints.MapGroup("/apps/family-ai/api").RequireAuthorization(policy);

        api.MapGet("/status", (IChatProvider chatProvider, IElevenLabsClient elevenLabs,
            IOptions<ElevenLabsOptions> elOptions) => Results.Ok(new
        {
            chatAvailable = chatProvider.IsAvailable,
            chatProvider = chatProvider.ProviderName,
            ttsAvailable = elevenLabs.IsConfigured,
            liveAvailable = elevenLabs.IsConfigured && elOptions.Value.LiveConversationsEnabled,
        }));

        api.MapGet("/personalities", async (FamilyAiDbContext db, CancellationToken ct) =>
        {
            var personalities = await db.Personalities.AsNoTracking()
                .Where(p => p.IsEnabled)
                .OrderBy(p => p.DisplayOrder).ThenBy(p => p.Name)
                .Select(p => new
                {
                    id = p.Id,
                    name = p.Name,
                    initials = p.Initials,
                    color = p.AvatarColor,
                    description = p.Description,
                    hasVoice = p.ElevenLabsVoiceId != null,
                    hasAgent = p.ElevenLabsAgentId != null,
                })
                .ToListAsync(ct);
            return Results.Ok(personalities);
        });

        api.MapGet("/conversations", async (ClaimsPrincipal user, ConversationService conversations,
                CancellationToken ct) =>
            Results.Ok(await conversations.GetConversationsAsync(UserId(user), ct)));

        api.MapPost("/conversations", async (CreateConversationRequest request, ClaimsPrincipal user,
                ConversationService conversations, CancellationToken ct) =>
            {
                if (!Enum.TryParse<ConversationMode>(request.Mode, true, out var mode)
                    || mode == ConversationMode.Live)
                {
                    return Results.BadRequest(new { error = "Ogiltigt konversationsläge." });
                }

                var conversation = await conversations.CreateConversationAsync(
                    UserId(user), mode, request.PersonalityId, ct);
                return conversation is null
                    ? Results.BadRequest(new { error = "Konversationen kunde inte skapas. Kontrollera att det finns aktiva personligheter." })
                    : Results.Ok(new { id = conversation.Id, title = conversation.Title, mode = conversation.Mode.ToString() });
            })
            .AddEndpointFilter<AntiforgeryEndpointFilter>();

        api.MapGet("/conversations/{id:guid}/messages", async (Guid id, ClaimsPrincipal user,
            ConversationService conversations, CancellationToken ct) =>
        {
            var conversation = await conversations.GetConversationAsync(UserId(user), id, ct);
            if (conversation is null)
            {
                return Results.NotFound();
            }

            return Results.Ok(await conversations.GetMessagesAsync(UserId(user), id, ct));
        });

        api.MapPost("/conversations/{id:guid}/messages", async (Guid id, PostMessageRequest request,
                ClaimsPrincipal user, ConversationService conversations, CancellationToken ct) =>
            {
                var result = await conversations.PostMessageAsync(UserId(user), DisplayName(user), id,
                    request.Text ?? string.Empty, ct);
                return result.Succeeded
                    ? Results.Ok(result.NewMessages)
                    : Results.BadRequest(new { error = result.Error });
            })
            .AddEndpointFilter<AntiforgeryEndpointFilter>();

        api.MapDelete("/conversations/{id:guid}", async (Guid id, ClaimsPrincipal user,
                ConversationService conversations, IAuditLogger audit, CancellationToken ct) =>
            {
                var deleted = await conversations.DeleteConversationAsync(UserId(user), id, ct);
                if (deleted)
                {
                    await audit.LogAsync("familyai", "conversation-deleted", UserId(user), id.ToString(),
                        cancellationToken: ct);
                }

                return deleted ? Results.NoContent() : Results.NotFound();
            })
            .AddEndpointFilter<AntiforgeryEndpointFilter>();

        api.MapGet("/messages/{id:guid}/audio", async (Guid id, ClaimsPrincipal user, FamilyAiDbContext db,
            IElevenLabsClient elevenLabs, UsageTracker usage, IOptions<UsageLimitOptions> limits,
            CancellationToken ct) =>
        {
            if (!elevenLabs.IsConfigured)
            {
                return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
            }

            var userId = UserId(user);
            // Ownership and voice approval are both resolved server-side; clients can only
            // reference a message id inside their own conversations.
            var message = await db.Messages.AsNoTracking()
                .Where(m => m.Id == id && m.Conversation!.UserId == userId
                            && m.Role == MessageRole.Assistant && m.PersonalityId != null)
                .Select(m => new
                {
                    m.Content,
                    VoiceId = m.Personality!.ElevenLabsVoiceId,
                    Language = m.Personality.PreferredLanguage,
                })
                .SingleOrDefaultAsync(ct);
            if (message is null || string.IsNullOrEmpty(message.VoiceId))
            {
                return Results.NotFound();
            }

            if (!usage.TryReserveTtsCharacters(userId, message.Content.Length, limits.Value.MaxTtsCharactersPerDay))
            {
                return Results.StatusCode(StatusCodes.Status429TooManyRequests);
            }

            try
            {
                var speech = await elevenLabs.TextToSpeechAsync(message.VoiceId, message.Content,
                    message.Language, ct);
                return Results.File(speech.Audio, speech.ContentType);
            }
            catch (HttpRequestException ex)
            {
                return Results.Problem(ex.Message, statusCode: StatusCodes.Status502BadGateway);
            }
        });

        api.MapPost("/live/session", async (LiveSessionRequest request, ClaimsPrincipal user,
                FamilyAiDbContext db, IElevenLabsClient elevenLabs, IOptions<ElevenLabsOptions> elOptions,
                IAuditLogger audit, CancellationToken ct) =>
            {
                if (!elevenLabs.IsConfigured || !elOptions.Value.LiveConversationsEnabled)
                {
                    return Results.StatusCode(StatusCodes.Status503ServiceUnavailable);
                }

                // Agent ids come exclusively from the server-side personality record.
                var personality = await db.Personalities.AsNoTracking()
                    .SingleOrDefaultAsync(p => p.Id == request.PersonalityId && p.IsEnabled, ct);
                if (personality?.ElevenLabsAgentId is null)
                {
                    return Results.NotFound(new { error = "Personligheten har ingen konfigurerad live-agent." });
                }

                try
                {
                    var session = await elevenLabs.CreateConversationSessionAsync(personality.ElevenLabsAgentId, ct);
                    await audit.LogAsync("familyai", "live-session-issued", UserId(user), personality.Id.ToString(),
                        cancellationToken: ct);
                    return Results.Ok(new { signedUrl = session.SignedUrl });
                }
                catch (HttpRequestException ex)
                {
                    return Results.Problem(ex.Message, statusCode: StatusCodes.Status502BadGateway);
                }
            })
            .AddEndpointFilter<AntiforgeryEndpointFilter>();
    }

    private static string UserId(ClaimsPrincipal user) =>
        user.FindFirstValue(ClaimTypes.NameIdentifier)
        ?? throw new InvalidOperationException("Authenticated user id missing.");

    private static string DisplayName(ClaimsPrincipal user) =>
        user.FindFirstValue("dennis:displayname") ?? user.Identity?.Name ?? "du";

    public record CreateConversationRequest(string Mode, Guid? PersonalityId);

    public record PostMessageRequest(string? Text);

    public record LiveSessionRequest(Guid PersonalityId);
}

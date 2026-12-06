using Dennis.Core.Options;
using Dennis.Modules.FamilyAI.Data;
using Dennis.Modules.FamilyAI.Entities;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dennis.Modules.FamilyAI.Services;

public record ConversationSummary(Guid Id, string Title, ConversationMode Mode, DateTime UpdatedAtUtc);

public record MessageDto(Guid Id, string Role, Guid? PersonalityId, string? PersonalityName,
    string? PersonalityInitials, string? PersonalityColor, bool HasVoice, string Content, DateTime CreatedAtUtc);

public record PostMessageResult(bool Succeeded, string? Error, IReadOnlyList<MessageDto> NewMessages);

/// <summary>
/// Conversation orchestration with strict per-user ownership. All reads and writes filter
/// on the owning user id at the query level.
/// </summary>
public class ConversationService(
    FamilyAiDbContext dbContext,
    IChatProvider chatProvider,
    IOptions<UsageLimitOptions> usageLimits)
{
    public async Task<IReadOnlyList<ConversationSummary>> GetConversationsAsync(string userId,
        CancellationToken ct = default)
    {
        return await dbContext.Conversations.AsNoTracking()
            .Where(c => c.UserId == userId)
            .OrderByDescending(c => c.UpdatedAtUtc)
            .Take(50)
            .Select(c => new ConversationSummary(c.Id, c.Title, c.Mode, c.UpdatedAtUtc))
            .ToListAsync(ct);
    }

    public async Task<Conversation?> GetConversationAsync(string userId, Guid conversationId,
        CancellationToken ct = default)
    {
        // Ownership is part of the query itself: other users' conversations are invisible.
        return await dbContext.Conversations.AsNoTracking()
            .Where(c => c.Id == conversationId && c.UserId == userId)
            .SingleOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyList<MessageDto>> GetMessagesAsync(string userId, Guid conversationId,
        CancellationToken ct = default)
    {
        var owns = await dbContext.Conversations.AsNoTracking()
            .AnyAsync(c => c.Id == conversationId && c.UserId == userId, ct);
        if (!owns)
        {
            return [];
        }

        return await dbContext.Messages.AsNoTracking()
            .Where(m => m.ConversationId == conversationId)
            .OrderBy(m => m.CreatedAtUtc)
            .Select(m => new MessageDto(
                m.Id,
                m.Role == MessageRole.User ? "user" : "assistant",
                m.PersonalityId,
                m.Personality != null ? m.Personality.Name : null,
                m.Personality != null ? m.Personality.Initials : null,
                m.Personality != null ? m.Personality.AvatarColor : null,
                m.Personality != null && m.Personality.ElevenLabsVoiceId != null,
                m.Content,
                m.CreatedAtUtc))
            .ToListAsync(ct);
    }

    public async Task<Conversation?> CreateConversationAsync(string userId, ConversationMode mode,
        Guid? personalityId, CancellationToken ct = default)
    {
        AiPersonality? personality = null;

        if (mode == ConversationMode.Random)
        {
            var eligible = await dbContext.Personalities.AsNoTracking()
                .Where(p => p.IsEnabled)
                .ToListAsync(ct);
            if (eligible.Count == 0)
            {
                return null;
            }

            personality = eligible[System.Security.Cryptography.RandomNumberGenerator.GetInt32(eligible.Count)];
        }
        else if (mode == ConversationMode.Individual)
        {
            if (personalityId is null)
            {
                return null;
            }

            personality = await dbContext.Personalities.AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == personalityId && p.IsEnabled, ct);
            if (personality is null)
            {
                return null;
            }
        }

        var conversation = new Conversation
        {
            UserId = userId,
            Mode = mode,
            PrimaryPersonalityId = personality?.Id,
            Title = mode switch
            {
                ConversationMode.Individual or ConversationMode.Random when personality is not null =>
                    $"Chatt med {personality.Name}",
                ConversationMode.FamilyChat => "Familjechatt",
                ConversationMode.Discussion => "Familjediskussion",
                _ => "Ny konversation",
            },
        };
        dbContext.Conversations.Add(conversation);
        await dbContext.SaveChangesAsync(ct);
        return conversation;
    }

    public async Task<bool> DeleteConversationAsync(string userId, Guid conversationId, CancellationToken ct = default)
    {
        var conversation = await dbContext.Conversations
            .SingleOrDefaultAsync(c => c.Id == conversationId && c.UserId == userId, ct);
        if (conversation is null)
        {
            return false;
        }

        dbContext.Conversations.Remove(conversation);
        await dbContext.SaveChangesAsync(ct);
        return true;
    }

    public async Task<PostMessageResult> PostMessageAsync(string userId, string userDisplayName,
        Guid conversationId, string text, CancellationToken ct = default)
    {
        var limits = usageLimits.Value;
        text = text.Trim();
        if (text.Length == 0)
        {
            return new PostMessageResult(false, "Meddelandet är tomt.", []);
        }

        if (text.Length > limits.MaxMessageLength)
        {
            return new PostMessageResult(false, $"Meddelandet är för långt (max {limits.MaxMessageLength} tecken).", []);
        }

        if (!chatProvider.IsAvailable)
        {
            return new PostMessageResult(false, "Ingen AI-tjänst är konfigurerad ännu.", []);
        }

        var conversation = await dbContext.Conversations
            .SingleOrDefaultAsync(c => c.Id == conversationId && c.UserId == userId, ct);
        if (conversation is null)
        {
            return new PostMessageResult(false, "Konversationen hittades inte.", []);
        }

        // Simple per-user rate limit on recent messages.
        var oneMinuteAgo = DateTime.UtcNow.AddMinutes(-1);
        var recentCount = await dbContext.Messages
            .CountAsync(m => m.Conversation!.UserId == userId && m.Role == MessageRole.User
                             && m.CreatedAtUtc >= oneMinuteAgo, ct);
        if (recentCount >= limits.MaxMessagesPerMinute)
        {
            return new PostMessageResult(false, "Du skickar meddelanden för snabbt. Vänta en stund.", []);
        }

        var userMessage = new ConversationMessage
        {
            ConversationId = conversation.Id,
            Role = MessageRole.User,
            Content = text,
        };
        dbContext.Messages.Add(userMessage);

        var responders = await SelectRespondersAsync(conversation, text, ct);
        if (responders.Count == 0)
        {
            return new PostMessageResult(false, "Det finns inga aktiva personligheter ännu.", []);
        }

        var history = await dbContext.Messages.AsNoTracking()
            .Where(m => m.ConversationId == conversation.Id)
            .OrderBy(m => m.CreatedAtUtc)
            .Select(m => new { m.Role, PersonalityName = m.Personality != null ? m.Personality.Name : null, m.Content })
            .ToListAsync(ct);
        var historyTuples = history
            .Select(h => (h.Role, h.PersonalityName, h.Content))
            .Append((MessageRole.User, (string?)null, text))
            .ToList();

        var newMessages = new List<ConversationMessage>();
        foreach (var personality in responders)
        {
            ct.ThrowIfCancellationRequested();
            string reply;
            try
            {
                reply = await chatProvider.GenerateReplyAsync(
                    new ChatContext(personality, historyTuples, userDisplayName, limits.MaxResponseLength), ct);
            }
            catch (Exception ex) when (ex is HttpRequestException
                                       || (ex is TaskCanceledException && !ct.IsCancellationRequested))
            {
                // Nothing has been saved yet, so the failed turn leaves no partial history.
                // Provider messages are sanitized; transport errors (with inner exceptions) are not shown.
                return new PostMessageResult(false, ex is HttpRequestException { InnerException: null }
                    ? ex.Message
                    : "AI-tjänsten kunde inte nås. Försök igen om en stund.", []);
            }

            var assistantMessage = new ConversationMessage
            {
                ConversationId = conversation.Id,
                Role = MessageRole.Assistant,
                PersonalityId = personality.Id,
                Content = reply,
            };
            dbContext.Messages.Add(assistantMessage);
            newMessages.Add(assistantMessage);
            historyTuples.Add((MessageRole.Assistant, personality.Name, reply));
        }

        conversation.UpdatedAtUtc = DateTime.UtcNow;
        await dbContext.SaveChangesAsync(ct);

        var personalityMap = responders.ToDictionary(p => p.Id);
        var dtos = new List<MessageDto>
        {
            new(userMessage.Id, "user", null, null, null, null, false, userMessage.Content, userMessage.CreatedAtUtc),
        };
        dtos.AddRange(newMessages.Select(m =>
        {
            var p = personalityMap[m.PersonalityId!.Value];
            return new MessageDto(m.Id, "assistant", p.Id, p.Name, p.Initials, p.AvatarColor,
                p.ElevenLabsVoiceId != null, m.Content, m.CreatedAtUtc);
        }));
        return new PostMessageResult(true, null, dtos);
    }

    /// <summary>
    /// Deterministic orchestration decides which personalities respond; speaker attribution
    /// therefore always comes from application logic, never guessing.
    /// </summary>
    private async Task<List<AiPersonality>> SelectRespondersAsync(Conversation conversation, string text,
        CancellationToken ct)
    {
        if (conversation.Mode is ConversationMode.Individual or ConversationMode.Random
            && conversation.PrimaryPersonalityId is not null)
        {
            var primary = await dbContext.Personalities.AsNoTracking()
                .SingleOrDefaultAsync(p => p.Id == conversation.PrimaryPersonalityId && p.IsEnabled, ct);
            return primary is null ? [] : [primary];
        }

        var enabled = await dbContext.Personalities.AsNoTracking()
            .Where(p => p.IsEnabled)
            .OrderBy(p => p.DisplayOrder)
            .ToListAsync(ct);
        if (enabled.Count == 0)
        {
            return [];
        }

        if (conversation.Mode == ConversationMode.FamilyChat)
        {
            // Pick the personality whose interests best match the message, falling back to random.
            var lowered = text.ToLowerInvariant();
            var best = enabled
                .Select(p => (Personality: p, Score: p.Interests
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Count(i => i.Length > 2 && lowered.Contains(i.ToLowerInvariant()))))
                .OrderByDescending(x => x.Score)
                .First();
            return best.Score > 0
                ? [best.Personality]
                : [enabled[System.Security.Cryptography.RandomNumberGenerator.GetInt32(enabled.Count)]];
        }

        if (conversation.Mode == ConversationMode.Discussion)
        {
            // Bounded number of turns per round to control cost.
            return enabled.Take(Math.Max(1, usageLimits.Value.MaxDiscussionTurns)).ToList();
        }

        return [enabled[0]];
    }
}

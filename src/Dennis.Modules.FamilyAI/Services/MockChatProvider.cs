using System.Security.Cryptography;

namespace Dennis.Modules.FamilyAI.Services;

/// <summary>
/// MOCK PROVIDER — development and automated tests only. Produces simulated,
/// personality-flavored replies without calling any paid API. The UI labels
/// conversations backed by this provider as simulated.
/// </summary>
public class MockChatProvider : IChatProvider
{
    public string ProviderName => "Mock (simulerade svar)";

    public bool IsAvailable => true;

    public Task<string> GenerateReplyAsync(ChatContext context, CancellationToken cancellationToken = default)
    {
        var p = context.Personality;
        var lastUserMessage = context.History.LastOrDefault(m => m.Role == Entities.MessageRole.User).Content ?? "";

        var phrases = p.TypicalPhrases
            .Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        var interests = p.Interests
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

        var parts = new List<string>();
        if (phrases.Length > 0)
        {
            parts.Add(phrases[RandomNumberGenerator.GetInt32(phrases.Length)]);
        }

        var topic = Summarize(lastUserMessage);
        parts.Add(topic.Length > 0
            ? $"Intressant att du tar upp {topic}!"
            : $"Hej {context.UserDisplayName}, kul att du hör av dig!");

        if (interests.Length > 0)
        {
            parts.Add($"Det påminner mig faktiskt om {interests[RandomNumberGenerator.GetInt32(interests.Length)].ToLowerInvariant()}.");
        }

        parts.Add("(Detta är ett simulerat svar – ingen AI-tjänst är ansluten ännu.)");

        var reply = string.Join(" ", parts);
        if (reply.Length > context.MaxResponseLength)
        {
            reply = reply[..context.MaxResponseLength];
        }

        return Task.FromResult(reply);
    }

    private static string Summarize(string message)
    {
        var words = message.Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(w => w.Length > 3)
            .Take(4)
            .ToArray();
        return words.Length == 0 ? string.Empty : $"\"{string.Join(' ', words)}\"";
    }
}

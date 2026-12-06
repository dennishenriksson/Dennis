using Dennis.Modules.FamilyAI.Entities;

namespace Dennis.Modules.FamilyAI.Services;

/// <summary>Context passed to a chat provider for one reply generation.</summary>
public record ChatContext(
    AiPersonality Personality,
    IReadOnlyList<(MessageRole Role, string? PersonalityName, string Content)> History,
    string UserDisplayName,
    int MaxResponseLength);

/// <summary>
/// Generates one personality reply. Implementations: a clearly labeled mock (development
/// and tests) and, when configured, provider-backed implementations. The abstraction keeps
/// the door open for a separate language model provider later.
/// </summary>
public interface IChatProvider
{
    /// <summary>Human-readable provider label shown on the integration status page.</summary>
    string ProviderName { get; }

    /// <summary>True when the provider can actually generate replies.</summary>
    bool IsAvailable { get; }

    Task<string> GenerateReplyAsync(ChatContext context, CancellationToken cancellationToken = default);
}

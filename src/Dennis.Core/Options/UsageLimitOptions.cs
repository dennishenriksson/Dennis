namespace Dennis.Core.Options;

/// <summary>Cost and usage controls ("UsageLimits" section).</summary>
public class UsageLimitOptions
{
    public const string SectionName = "UsageLimits";

    /// <summary>Maximum length of a single user message.</summary>
    public int MaxMessageLength { get; set; } = 2000;

    /// <summary>Maximum generated response length requested from providers (characters).</summary>
    public int MaxResponseLength { get; set; } = 2000;

    /// <summary>Maximum AI turns in one group discussion round.</summary>
    public int MaxDiscussionTurns { get; set; } = 6;

    /// <summary>Maximum live conversation duration (seconds).</summary>
    public int MaxLiveSessionSeconds { get; set; } = 600;

    /// <summary>Maximum concurrent live sessions per user.</summary>
    public int MaxConcurrentSessionsPerUser { get; set; } = 1;

    /// <summary>Maximum chat messages per user per minute.</summary>
    public int MaxMessagesPerMinute { get; set; } = 20;

    /// <summary>Maximum TTS characters per user per day (local estimate, not provider billing).</summary>
    public int MaxTtsCharactersPerDay { get; set; } = 20000;
}

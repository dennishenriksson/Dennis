namespace Dennis.Core.Options;

/// <summary>ElevenLabs configuration ("ElevenLabs" section). The API key is strictly server-side.</summary>
public class ElevenLabsOptions
{
    public const string SectionName = "ElevenLabs";

    /// <summary>Master switch. When false the integration is unavailable and the portal degrades gracefully.</summary>
    public bool Enabled { get; set; }

    public string ApiKey { get; set; } = string.Empty;

    public string BaseUrl { get; set; } = "https://api.elevenlabs.io";

    /// <summary>Default TTS model.</summary>
    public string DefaultModelId { get; set; } = "eleven_multilingual_v2";

    /// <summary>Request timeout for ElevenLabs HTTP calls.</summary>
    public int TimeoutSeconds { get; set; } = 60;

    /// <summary>Enables the experimental realtime (live voice) conversation mode.</summary>
    public bool LiveConversationsEnabled { get; set; }

    /// <summary>LLM used by portal-managed agents (an ElevenLabs-supported model id).</summary>
    public string AgentLlm { get; set; } = "gemini-2.5-flash";

    /// <summary>TTS model used by portal-managed agents. Non-English agents need a multilingual model.</summary>
    public string AgentTtsModelId { get; set; } = "eleven_flash_v2_5";

    /// <summary>Maximum concurrent conversations per managed agent (enforced by ElevenLabs).</summary>
    public int AgentConcurrencyLimit { get; set; } = 2;

    /// <summary>Maximum conversations per day per managed agent (enforced by ElevenLabs).</summary>
    public int AgentDailyLimit { get; set; } = 50;

    public bool IsConfigured => Enabled && !string.IsNullOrWhiteSpace(ApiKey);
}

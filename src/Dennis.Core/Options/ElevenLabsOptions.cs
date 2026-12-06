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

    public bool IsConfigured => Enabled && !string.IsNullOrWhiteSpace(ApiKey);
}

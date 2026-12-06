namespace Dennis.Core.Abstractions;

/// <summary>A voice available in the connected ElevenLabs account.</summary>
public record ElevenLabsVoice(string VoiceId, string Name, string? Category, string? Description, string? PreviewUrl);

/// <summary>Result of a text-to-speech synthesis.</summary>
public record SpeechResult(byte[] Audio, string ContentType);

/// <summary>Short-lived credential for a realtime conversation session.</summary>
public record ConversationSession(string? Token, string? SignedUrl, string AgentId);

/// <summary>
/// Server-side ElevenLabs client. The API key never leaves the server.
/// Implementations must throw <see cref="ElevenLabsUnavailableException"/> when the
/// integration is not configured.
/// </summary>
public interface IElevenLabsClient
{
    /// <summary>True when an API key is configured and the integration is enabled.</summary>
    bool IsConfigured { get; }

    /// <summary>Lists voices available in the connected account.</summary>
    Task<IReadOnlyList<ElevenLabsVoice>> GetVoicesAsync(CancellationToken cancellationToken = default);

    /// <summary>Synthesizes speech for the given text with an approved voice.</summary>
    Task<SpeechResult> TextToSpeechAsync(string voiceId, string text, string? languageCode = null,
        CancellationToken cancellationToken = default);

    /// <summary>Obtains a short-lived realtime conversation credential for a private agent.</summary>
    Task<ConversationSession> CreateConversationSessionAsync(string agentId,
        CancellationToken cancellationToken = default);

    /// <summary>Verifies connectivity and credentials (used by the owner status page).</summary>
    Task<(bool Ok, string Message)> CheckHealthAsync(CancellationToken cancellationToken = default);
}

/// <summary>Thrown when the ElevenLabs integration is disabled or not configured.</summary>
public class ElevenLabsUnavailableException : InvalidOperationException
{
    public ElevenLabsUnavailableException() : base("The ElevenLabs integration is not configured.") { }
}

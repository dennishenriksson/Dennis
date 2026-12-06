namespace Dennis.Modules.FamilyAI.Entities;

/// <summary>
/// A configured AI personality. Personalities are fictional AI characters;
/// they are always presented as AI and never as statements by real people.
/// </summary>
public class AiPersonality
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public required string Name { get; set; }

    /// <summary>Short initials shown in the avatar bubble (max 3 chars).</summary>
    public string Initials { get; set; } = string.Empty;

    /// <summary>Accent color for the avatar (hex, e.g. "#c96f4a").</summary>
    public string AvatarColor { get; set; } = "#c96f4a";

    public string Description { get; set; } = string.Empty;

    /// <summary>System-style behavioral instructions.</summary>
    public string Instructions { get; set; } = string.Empty;

    public string SpeakingStyle { get; set; } = string.Empty;

    public string Interests { get; set; } = string.Empty;

    public string Humor { get; set; } = string.Empty;

    /// <summary>Typical expressions, one per line.</summary>
    public string TypicalPhrases { get; set; } = string.Empty;

    /// <summary>Preferred conversation language (BCP-47, e.g. "sv").</summary>
    public string PreferredLanguage { get; set; } = "sv";

    /// <summary>Approved ElevenLabs voice. Only settable by the owner, never by ordinary clients.</summary>
    public string? ElevenLabsVoiceId { get; set; }

    /// <summary>Optional ElevenLabs conversational agent for live mode.</summary>
    public string? ElevenLabsAgentId { get; set; }

    /// <summary>
    /// True when the portal owns the agent configuration and pushes prompt, voice and limits
    /// to ElevenLabs on save. False for agents configured manually in ElevenLabs.
    /// </summary>
    public bool ElevenLabsAgentManaged { get; set; }

    public bool IsEnabled { get; set; } = true;

    public int DisplayOrder { get; set; }

    /// <summary>
    /// True when the voice is based on a real adult's voice. Requires explicit informed consent.
    /// </summary>
    public bool VoiceIsRealPerson { get; set; }

    /// <summary>Non-sensitive note describing the consent record for a real person's voice.</summary>
    public string? VoiceConsentNote { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

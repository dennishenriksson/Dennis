namespace Dennis.Modules.FamilyAI.Entities;

public enum MessageRole
{
    User = 0,
    Assistant = 1,
}

/// <summary>A single message in a conversation.</summary>
public class ConversationMessage
{
    public Guid Id { get; set; } = Guid.NewGuid();

    public Guid ConversationId { get; set; }

    public Conversation? Conversation { get; set; }

    public MessageRole Role { get; set; }

    /// <summary>Responding personality (assistant messages only, attribution from orchestration logic).</summary>
    public Guid? PersonalityId { get; set; }

    public AiPersonality? Personality { get; set; }

    public required string Content { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;
}

namespace Dennis.Modules.FamilyAI.Entities;

public enum ConversationMode
{
    /// <summary>Direct chat with one chosen personality.</summary>
    Individual = 0,

    /// <summary>The application decides which personality responds.</summary>
    FamilyChat = 1,

    /// <summary>Several personalities contribute, bounded by a turn limit.</summary>
    Discussion = 2,

    /// <summary>A random eligible personality is selected for the conversation.</summary>
    Random = 3,

    /// <summary>Realtime voice conversation (feature-flagged).</summary>
    Live = 4,
}

/// <summary>A conversation owned by a single user. Cross-user access is always rejected.</summary>
public class Conversation
{
    public Guid Id { get; set; } = Guid.NewGuid();

    /// <summary>Owning portal user. Enforced on every query.</summary>
    public required string UserId { get; set; }

    public ConversationMode Mode { get; set; }

    public string Title { get; set; } = string.Empty;

    /// <summary>Primary personality for individual/random conversations.</summary>
    public Guid? PrimaryPersonalityId { get; set; }

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public DateTime UpdatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<ConversationMessage> Messages { get; set; } = [];
}

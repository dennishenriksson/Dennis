using Dennis.Modules.FamilyAI.Entities;
using Microsoft.EntityFrameworkCore;

namespace Dennis.Modules.FamilyAI.Data;

/// <summary>Family AI module database context (schema "familyai", same database as the portal).</summary>
public class FamilyAiDbContext(DbContextOptions<FamilyAiDbContext> options) : DbContext(options)
{
    public DbSet<AiPersonality> Personalities => Set<AiPersonality>();
    public DbSet<Conversation> Conversations => Set<Conversation>();
    public DbSet<ConversationMessage> Messages => Set<ConversationMessage>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        builder.HasDefaultSchema("familyai");

        builder.Entity<AiPersonality>(e =>
        {
            e.ToTable("Personalities");
            e.Property(p => p.Name).HasMaxLength(128);
            e.Property(p => p.Initials).HasMaxLength(3);
            e.Property(p => p.AvatarColor).HasMaxLength(16);
            e.Property(p => p.Description).HasMaxLength(1024);
            e.Property(p => p.Instructions).HasMaxLength(4000);
            e.Property(p => p.SpeakingStyle).HasMaxLength(1024);
            e.Property(p => p.Interests).HasMaxLength(1024);
            e.Property(p => p.Humor).HasMaxLength(1024);
            e.Property(p => p.TypicalPhrases).HasMaxLength(2048);
            e.Property(p => p.PreferredLanguage).HasMaxLength(16);
            e.Property(p => p.ElevenLabsVoiceId).HasMaxLength(64);
            e.Property(p => p.ElevenLabsAgentId).HasMaxLength(64);
            e.Property(p => p.VoiceConsentNote).HasMaxLength(1024);
        });

        builder.Entity<Conversation>(e =>
        {
            e.ToTable("Conversations");
            e.Property(c => c.UserId).HasMaxLength(450);
            e.Property(c => c.Title).HasMaxLength(256);
            e.HasIndex(c => new { c.UserId, c.UpdatedAtUtc });
        });

        builder.Entity<ConversationMessage>(e =>
        {
            e.ToTable("Messages");
            e.Property(m => m.Content).HasMaxLength(8000);
            e.HasIndex(m => new { m.ConversationId, m.CreatedAtUtc });
            e.HasOne(m => m.Conversation)
                .WithMany(c => c.Messages)
                .HasForeignKey(m => m.ConversationId)
                .OnDelete(DeleteBehavior.Cascade);
            e.HasOne(m => m.Personality)
                .WithMany()
                .HasForeignKey(m => m.PersonalityId)
                .OnDelete(DeleteBehavior.SetNull);
        });
    }
}

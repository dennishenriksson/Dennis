using Dennis.Core.Entities;
using Dennis.Infrastructure.Identity;
using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace Dennis.Infrastructure.Data;

/// <summary>
/// Portal database context. Identity tables live in the "identity" schema,
/// portal tables in the "portal" schema. Family AI has its own context/schema.
/// </summary>
public class DennisDbContext(DbContextOptions<DennisDbContext> options)
    : IdentityDbContext<ApplicationUser>(options), IDataProtectionKeyContext
{
    public DbSet<PortalApplication> Applications => Set<PortalApplication>();
    public DbSet<UserApplication> UserApplications => Set<UserApplication>();
    public DbSet<Invitation> Invitations => Set<Invitation>();
    public DbSet<AuditEvent> AuditEvents => Set<AuditEvent>();
    public DbSet<UserAvatar> UserAvatars => Set<UserAvatar>();
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder builder)
    {
        base.OnModelCreating(builder);

        builder.HasDefaultSchema("identity");

        builder.Entity<PortalApplication>(e =>
        {
            e.ToTable("Applications", "portal");
            e.HasIndex(a => a.Key).IsUnique();
            e.Property(a => a.Key).HasMaxLength(64);
            e.Property(a => a.Name).HasMaxLength(128);
            e.Property(a => a.Description).HasMaxLength(512);
            e.Property(a => a.Icon).HasMaxLength(64);
            e.Property(a => a.Route).HasMaxLength(256);
        });

        builder.Entity<UserApplication>(e =>
        {
            e.ToTable("UserApplications", "portal");
            e.HasKey(ua => new { ua.UserId, ua.ApplicationId });
            e.Property(ua => ua.UserId).HasMaxLength(450);
            e.HasOne(ua => ua.Application)
                .WithMany(a => a.UserAssignments)
                .HasForeignKey(ua => ua.ApplicationId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<Invitation>(e =>
        {
            e.ToTable("Invitations", "portal");
            e.HasIndex(i => i.TokenHash).IsUnique();
            e.Property(i => i.Email).HasMaxLength(256);
            e.Property(i => i.DisplayName).HasMaxLength(128);
            e.Property(i => i.TokenHash).HasMaxLength(64);
            e.Property(i => i.ApplicationKeys).HasMaxLength(1024);
        });

        builder.Entity<AuditEvent>(e =>
        {
            e.ToTable("AuditEvents", "portal");
            e.HasIndex(a => a.OccurredAtUtc);
            e.Property(a => a.Category).HasMaxLength(64);
            e.Property(a => a.Action).HasMaxLength(128);
            e.Property(a => a.UserId).HasMaxLength(450);
            e.Property(a => a.TargetId).HasMaxLength(450);
            e.Property(a => a.Details).HasMaxLength(1024);
        });

        builder.Entity<UserAvatar>(e =>
        {
            e.ToTable("UserAvatars", "portal");
            e.HasKey(a => a.UserId);
            e.Property(a => a.UserId).HasMaxLength(450);
            e.Property(a => a.ContentType).HasMaxLength(64);
            e.HasOne<ApplicationUser>()
                .WithOne()
                .HasForeignKey<UserAvatar>(a => a.UserId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        builder.Entity<DataProtectionKey>().ToTable("DataProtectionKeys", "portal");
    }
}

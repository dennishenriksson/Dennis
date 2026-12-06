using Dennis.Core.Abstractions;
using Dennis.Core.Entities;
using Dennis.Core.Options;
using Dennis.Infrastructure.Data;
using Dennis.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dennis.Infrastructure.Services;

public record InvitationResult(bool Succeeded, string? Error, Invitation? Invitation, string? RawToken);

/// <summary>Creates, validates and consumes single-use invitations.</summary>
public class InvitationService(
    DennisDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    IOptions<PortalOptions> portalOptions,
    IAuditLogger auditLogger)
{
    /// <summary>Creates (or replaces) a pending invitation and returns the raw token for the email link.</summary>
    public async Task<InvitationResult> CreateAsync(string email, string displayName,
        IEnumerable<string> applicationKeys, string? createdByUserId, CancellationToken ct = default)
    {
        email = email.Trim();
        var normalizedEmail = email.ToUpperInvariant();

        var existingUser = await userManager.FindByEmailAsync(email);
        if (existingUser is not null)
        {
            return new InvitationResult(false, "A user with this email address already exists.", null, null);
        }

        // Replace any previous pending invitation for the same address.
        var previous = await dbContext.Invitations
            .Where(i => i.Email.ToUpper() == normalizedEmail && i.ConsumedAtUtc == null)
            .ToListAsync(ct);
        dbContext.Invitations.RemoveRange(previous);

        var rawToken = InvitationTokenHelper.GenerateToken();
        var invitation = new Invitation
        {
            Email = email,
            DisplayName = displayName.Trim(),
            TokenHash = InvitationTokenHelper.HashToken(rawToken),
            ApplicationKeys = string.Join(',', applicationKeys.Select(k => k.Trim()).Where(k => k.Length > 0)),
            ExpiresAtUtc = DateTime.UtcNow.AddHours(portalOptions.Value.InvitationLifetimeHours),
            CreatedByUserId = createdByUserId,
        };
        dbContext.Invitations.Add(invitation);
        await dbContext.SaveChangesAsync(ct);

        await auditLogger.LogAsync("admin", "user-invited", createdByUserId, invitation.Id.ToString(), cancellationToken: ct);
        return new InvitationResult(true, null, invitation, rawToken);
    }

    /// <summary>Returns the invitation when the token is valid, unconsumed and unexpired.</summary>
    public async Task<Invitation?> ValidateAsync(string rawToken, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            return null;
        }

        var hash = InvitationTokenHelper.HashToken(rawToken);
        var invitation = await dbContext.Invitations.SingleOrDefaultAsync(i => i.TokenHash == hash, ct);
        if (invitation is null || invitation.IsConsumed || invitation.IsExpired(DateTime.UtcNow))
        {
            return null;
        }

        return invitation;
    }

    /// <summary>
    /// Consumes the invitation: creates the user with the chosen password, confirms the email
    /// (the link itself proves mailbox ownership) and grants the preselected applications.
    /// </summary>
    public async Task<(IdentityResult Result, ApplicationUser? User)> ConsumeAsync(string rawToken, string password,
        CancellationToken ct = default)
    {
        var invitation = await ValidateAsync(rawToken, ct);
        if (invitation is null)
        {
            return (IdentityResult.Failed(new IdentityError
            {
                Code = "InvalidInvitation",
                Description = "The invitation is invalid, expired or already used.",
            }), null);
        }

        var user = new ApplicationUser
        {
            UserName = invitation.Email,
            Email = invitation.Email,
            DisplayName = invitation.DisplayName,
            EmailConfirmed = true,
        };

        var result = await userManager.CreateAsync(user, password);
        if (!result.Succeeded)
        {
            return (result, null);
        }

        invitation.ConsumedAtUtc = DateTime.UtcNow;

        var keys = invitation.ApplicationKeys
            .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (keys.Length > 0)
        {
            var apps = await dbContext.Applications.Where(a => keys.Contains(a.Key)).ToListAsync(ct);
            foreach (var app in apps)
            {
                dbContext.UserApplications.Add(new UserApplication
                {
                    UserId = user.Id,
                    ApplicationId = app.Id,
                    GrantedByUserId = invitation.CreatedByUserId,
                });
            }
        }

        await dbContext.SaveChangesAsync(ct);
        await auditLogger.LogAsync("auth", "invitation-accepted", user.Id, invitation.Id.ToString(), cancellationToken: ct);
        return (IdentityResult.Success, user);
    }
}

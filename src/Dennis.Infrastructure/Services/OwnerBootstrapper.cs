using Dennis.Core.Abstractions;
using Dennis.Core.Options;
using Dennis.Infrastructure.Data;
using Dennis.Infrastructure.Email;
using Dennis.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;

namespace Dennis.Infrastructure.Services;

/// <summary>
/// Idempotent first-time owner bootstrap. Ensures exactly one owner bound to the configured
/// email. Never creates default passwords and never logs tokens or passwords.
/// </summary>
public class OwnerBootstrapper(
    DennisDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    IDennisEmailSender emailSender,
    IOptions<PortalOptions> portalOptions,
    ILogger<OwnerBootstrapper> logger)
{
    public async Task BootstrapAsync(CancellationToken ct = default)
    {
        var options = portalOptions.Value;
        var ownerEmail = options.OwnerEmail?.Trim();
        if (string.IsNullOrWhiteSpace(ownerEmail))
        {
            logger.LogWarning("Portal:OwnerEmail is not configured; owner bootstrap skipped");
            return;
        }

        var owner = await userManager.FindByEmailAsync(ownerEmail);
        if (owner is null)
        {
            owner = new ApplicationUser
            {
                UserName = ownerEmail,
                Email = ownerEmail,
                DisplayName = "Dennis",
                IsOwner = true,
            };
            var create = await userManager.CreateAsync(owner);
            if (!create.Succeeded)
            {
                logger.LogError("Failed to create owner account: {Errors}",
                    string.Join("; ", create.Errors.Select(e => e.Code)));
                return;
            }

            logger.LogInformation("Owner account created for configured owner email");
        }

        // Enforce the single-owner invariant: only the configured email holds the flag.
        var rogueOwners = await dbContext.Users
            .Where(u => u.IsOwner && u.Id != owner.Id)
            .ToListAsync(ct);
        foreach (var rogue in rogueOwners)
        {
            rogue.IsOwner = false;
            logger.LogWarning("Removed owner flag from unexpected account {UserId}", rogue.Id);
        }

        if (!owner.IsOwner || owner.IsDisabled)
        {
            owner.IsOwner = true;
            owner.IsDisabled = false;
        }

        await dbContext.SaveChangesAsync(ct);

        var hasPassword = await userManager.HasPasswordAsync(owner);
        if (!hasPassword && !string.IsNullOrWhiteSpace(options.OwnerBootstrapPassword))
        {
            var addPassword = await userManager.AddPasswordAsync(owner, options.OwnerBootstrapPassword);
            if (addPassword.Succeeded)
            {
                if (!owner.EmailConfirmed)
                {
                    var token = await userManager.GenerateEmailConfirmationTokenAsync(owner);
                    await userManager.ConfirmEmailAsync(owner, token);
                }

                logger.LogInformation(
                    "Owner bootstrap password applied. Remove Portal:OwnerBootstrapPassword from configuration now.");
            }
            else
            {
                logger.LogError("Owner bootstrap password rejected: {Errors}",
                    string.Join("; ", addPassword.Errors.Select(e => e.Code)));
            }
        }
        else if (!hasPassword)
        {
            await TrySendOwnerInvitationAsync(owner, ct);
        }
    }

    private async Task TrySendOwnerInvitationAsync(ApplicationUser owner, CancellationToken ct)
    {
        // The owner user already exists, so the standard invitation flow (which creates users)
        // does not apply. Use an Identity password-reset token as the secure setup link instead.
        try
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(owner);
            var baseUrl = portalOptions.Value.PublicBaseUrl.TrimEnd('/');
            if (string.IsNullOrWhiteSpace(baseUrl))
            {
                logger.LogWarning(
                    "Owner has no password and Portal:PublicBaseUrl is missing; cannot send setup link. " +
                    "Set Portal:OwnerBootstrapPassword to complete bootstrap.");
                return;
            }

            var link = $"{baseUrl}/account/reset-password?email={Uri.EscapeDataString(owner.Email!)}&token={Uri.EscapeDataString(token)}";
            await emailSender.SendAsync(owner.Email!, "Aktivera ditt dennis.-konto",
                EmailTemplates.Invitation(owner.DisplayName, link, 24), ct);
            logger.LogInformation("Owner setup link sent to the configured owner email");
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex,
                "Could not deliver the owner setup link (email not configured?). " +
                "Set Portal:OwnerBootstrapPassword to complete bootstrap.");
        }
    }
}

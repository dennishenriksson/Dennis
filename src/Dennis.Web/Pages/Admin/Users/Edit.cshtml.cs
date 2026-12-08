using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Dennis.Core.Abstractions;
using Dennis.Core.Entities;
using Dennis.Infrastructure.Data;
using Dennis.Infrastructure.Identity;
using Dennis.Infrastructure.Services;
using Dennis.Web.Pages.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;

namespace Dennis.Web.Pages.Admin.Users;

public class EditModel(
    DennisDbContext dbContext,
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    ApplicationAccessService accessService,
    UserAvatarService avatarService,
    IAuditLogger auditLogger) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public ApplicationUser? TargetUser { get; private set; }

    public long? AvatarVersion { get; private set; }

    public IReadOnlyList<PortalApplication> Applications { get; private set; } = [];

    public HashSet<string> GrantedKeys { get; private set; } = [];

    [TempData]
    public string? StatusMessage { get; set; }

    [TempData]
    public string? AvatarError { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Ange ett visningsnamn.")]
        [MaxLength(128)]
        public string DisplayName { get; set; } = string.Empty;

        public List<string> ApplicationKeys { get; set; } = [];
    }

    public async Task<IActionResult> OnGetAsync(string id, CancellationToken ct)
    {
        if (!await LoadAsync(id, ct))
        {
            return NotFound();
        }

        Input = new InputModel
        {
            DisplayName = TargetUser!.DisplayName,
            ApplicationKeys = [.. GrantedKeys],
        };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string id, CancellationToken ct)
    {
        if (!await LoadAsync(id, ct))
        {
            return NotFound();
        }

        if (!ModelState.IsValid)
        {
            return Page();
        }

        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        TargetUser!.DisplayName = Input.DisplayName.Trim();
        await userManager.UpdateAsync(TargetUser);

        // Application access is irrelevant for the owner (always full access).
        if (!TargetUser.IsOwner)
        {
            var desired = Input.ApplicationKeys.ToHashSet();
            foreach (var app in Applications)
            {
                var has = GrantedKeys.Contains(app.Key);
                var wants = desired.Contains(app.Key);
                if (wants && !has)
                {
                    await accessService.GrantAsync(TargetUser.Id, app.Key, currentUserId, ct);
                    await auditLogger.LogAsync("admin", "app-access-granted", currentUserId,
                        TargetUser.Id, app.Key, ct);
                }
                else if (!wants && has)
                {
                    await accessService.RevokeAsync(TargetUser.Id, app.Key, ct);
                    await auditLogger.LogAsync("admin", "app-access-revoked", currentUserId,
                        TargetUser.Id, app.Key, ct);
                }
            }
        }

        StatusMessage = "Ändringarna har sparats.";
        return RedirectToPage("Index");
    }

    public async Task<IActionResult> OnPostToggleDisabledAsync(string id, CancellationToken ct)
    {
        if (!await LoadAsync(id, ct))
        {
            return NotFound();
        }

        // The owner can never be disabled.
        if (TargetUser!.IsOwner)
        {
            return RedirectToPage(new { id });
        }

        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        TargetUser.IsDisabled = !TargetUser.IsDisabled;
        await userManager.UpdateAsync(TargetUser);
        // Invalidate existing sessions immediately.
        await userManager.UpdateSecurityStampAsync(TargetUser);
        await auditLogger.LogAsync("admin", TargetUser.IsDisabled ? "user-disabled" : "user-enabled",
            currentUserId, TargetUser.Id, cancellationToken: ct);
        StatusMessage = TargetUser.IsDisabled ? "Användaren är avstängd." : "Användaren är aktiverad.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostRevokeSessionsAsync(string id, CancellationToken ct)
    {
        if (!await LoadAsync(id, ct))
        {
            return NotFound();
        }

        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        await userManager.UpdateSecurityStampAsync(TargetUser!);
        await auditLogger.LogAsync("admin", "sessions-revoked", currentUserId, TargetUser!.Id,
            cancellationToken: ct);
        StatusMessage = "Användarens sessioner har återkallats.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostDeleteAsync(string id, CancellationToken ct)
    {
        if (!await LoadAsync(id, ct))
        {
            return NotFound();
        }

        // The owner can never be deleted.
        if (TargetUser!.IsOwner)
        {
            return RedirectToPage(new { id });
        }

        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        await userManager.DeleteAsync(TargetUser);
        await auditLogger.LogAsync("admin", "user-deleted", currentUserId, TargetUser.Id,
            cancellationToken: ct);
        StatusMessage = "Användaren har tagits bort.";
        return RedirectToPage("Index");
    }

    public async Task<IActionResult> OnPostUploadAvatarAsync(string id, IFormFile? avatar, CancellationToken ct)
    {
        if (!await LoadAsync(id, ct))
        {
            return NotFound();
        }

        if (avatar is null || avatar.Length == 0)
        {
            AvatarError = "Välj en bild att ladda upp.";
            return RedirectToPage(new { id });
        }

        await using var stream = avatar.OpenReadStream();
        var result = await avatarService.SetAsync(TargetUser!.Id, stream, ct);
        if (result != AvatarUpdateResult.Updated)
        {
            AvatarError = AvatarViewModel.UploadErrorMessage(result);
            return RedirectToPage(new { id });
        }

        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        await auditLogger.LogAsync("admin", "avatar-updated", currentUserId, TargetUser.Id, cancellationToken: ct);
        await RefreshOwnSignInAsync(currentUserId);
        StatusMessage = "Profilbilden har uppdaterats.";
        return RedirectToPage(new { id });
    }

    public async Task<IActionResult> OnPostRemoveAvatarAsync(string id, CancellationToken ct)
    {
        if (!await LoadAsync(id, ct))
        {
            return NotFound();
        }

        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier)!;
        if (await avatarService.RemoveAsync(TargetUser!.Id, ct))
        {
            await auditLogger.LogAsync("admin", "avatar-removed", currentUserId, TargetUser.Id, cancellationToken: ct);
            await RefreshOwnSignInAsync(currentUserId);
        }

        StatusMessage = "Profilbilden har tagits bort.";
        return RedirectToPage(new { id });
    }

    // When the owner edits their own picture, reissue the cookie so the top bar updates immediately.
    private async Task RefreshOwnSignInAsync(string currentUserId)
    {
        if (TargetUser!.Id == currentUserId)
        {
            await signInManager.RefreshSignInAsync(TargetUser);
        }
    }

    private async Task<bool> LoadAsync(string id, CancellationToken ct)
    {
        TargetUser = await userManager.FindByIdAsync(id);
        if (TargetUser is null)
        {
            return false;
        }

        AvatarVersion = await avatarService.GetVersionAsync(TargetUser.Id, ct);
        Applications = await dbContext.Applications.AsNoTracking()
            .OrderBy(a => a.DisplayOrder)
            .ToListAsync(ct);

        GrantedKeys = (await dbContext.UserApplications.AsNoTracking()
                .Include(ua => ua.Application)
                .Where(ua => ua.UserId == id && ua.Application != null)
                .Select(ua => ua.Application!.Key)
                .ToListAsync(ct))
            .ToHashSet();
        return true;
    }
}

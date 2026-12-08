using System.ComponentModel.DataAnnotations;
using System.Text;
using Dennis.Core.Abstractions;
using Dennis.Infrastructure.Identity;
using Dennis.Infrastructure.Services;
using Dennis.Web.Pages.Shared;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Dennis.Web.Pages.Account;

public class ProfileModel(
    UserManager<ApplicationUser> userManager,
    SignInManager<ApplicationUser> signInManager,
    UserAvatarService avatarService,
    IAuditLogger auditLogger) : PageModel
{
    [TempData]
    public string? StatusMessage { get; set; }

    [TempData]
    public string? AvatarError { get; set; }

    public string UserId { get; private set; } = string.Empty;

    public long? AvatarVersion { get; private set; }

    [BindProperty]
    public PasswordInput Password { get; set; } = new();

    [BindProperty]
    public TwoFactorInput TwoFactor { get; set; } = new();

    public string DisplayName { get; private set; } = string.Empty;

    public string Email { get; private set; } = string.Empty;

    public bool TwoFactorEnabled { get; private set; }

    public string? AuthenticatorKey { get; private set; }

    public string? AuthenticatorUri { get; private set; }

    public IReadOnlyList<string> NewRecoveryCodes { get; private set; } = [];

    public class PasswordInput
    {
        [Required(ErrorMessage = "Ange ditt nuvarande lösenord.")]
        [DataType(DataType.Password)]
        public string Current { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ange ett nytt lösenord.")]
        [DataType(DataType.Password)]
        [MinLength(10, ErrorMessage = "Lösenordet måste vara minst 10 tecken.")]
        public string New { get; set; } = string.Empty;

        [DataType(DataType.Password)]
        [Compare(nameof(New), ErrorMessage = "Lösenorden matchar inte.")]
        public string Confirm { get; set; } = string.Empty;
    }

    public class TwoFactorInput
    {
        public string Code { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnGetAsync(bool setup2fa = false)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return RedirectToPage("Login");
        }

        await LoadAsync(user, setup2fa);
        return Page();
    }

    public async Task<IActionResult> OnPostChangePasswordAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return RedirectToPage("Login");
        }

        ModelState.Clear();
        if (!TryValidateModel(Password, nameof(Password)))
        {
            await LoadAsync(user, false);
            return Page();
        }

        var result = await userManager.ChangePasswordAsync(user, Password.Current, Password.New);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Code switch
                {
                    "PasswordMismatch" => "Fel nuvarande lösenord.",
                    _ => error.Description,
                });
            }

            await LoadAsync(user, false);
            return Page();
        }

        await signInManager.RefreshSignInAsync(user);
        await auditLogger.LogAsync("auth", "password-changed", user.Id);
        StatusMessage = "Lösenordet har uppdaterats.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostEnable2faAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return RedirectToPage("Login");
        }

        var code = TwoFactor.Code.Replace(" ", string.Empty);
        var valid = await userManager.VerifyTwoFactorTokenAsync(user,
            userManager.Options.Tokens.AuthenticatorTokenProvider, code);
        if (!valid)
        {
            ModelState.AddModelError(string.Empty, "Koden kunde inte verifieras. Kontrollera att klockan i din app stämmer.");
            await LoadAsync(user, setup2fa: true);
            return Page();
        }

        await userManager.SetTwoFactorEnabledAsync(user, true);
        NewRecoveryCodes = (await userManager.GenerateNewTwoFactorRecoveryCodesAsync(user, 10))?.ToList() ?? [];
        await auditLogger.LogAsync("auth", "2fa-enabled", user.Id);
        StatusMessage = "Tvåfaktorsautentisering är aktiverad. Spara dina återställningskoder!";
        await LoadAsync(user, false);
        return Page();
    }

    public async Task<IActionResult> OnPostDisable2faAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return RedirectToPage("Login");
        }

        await userManager.SetTwoFactorEnabledAsync(user, false);
        await userManager.ResetAuthenticatorKeyAsync(user);
        await auditLogger.LogAsync("auth", "2fa-disabled", user.Id);
        StatusMessage = "Tvåfaktorsautentisering är avstängd.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRevokeSessionsAsync()
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return RedirectToPage("Login");
        }

        // Updating the security stamp invalidates every session cookie for the account.
        await userManager.UpdateSecurityStampAsync(user);
        await signInManager.RefreshSignInAsync(user);
        await auditLogger.LogAsync("auth", "sessions-revoked", user.Id);
        StatusMessage = "Alla andra sessioner har loggats ut.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostUploadAvatarAsync(IFormFile? avatar, CancellationToken ct)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return RedirectToPage("Login");
        }

        if (avatar is null || avatar.Length == 0)
        {
            AvatarError = "Välj en bild att ladda upp.";
            return RedirectToPage();
        }

        await using var stream = avatar.OpenReadStream();
        var result = await avatarService.SetAsync(user.Id, stream, ct);
        if (result != AvatarUpdateResult.Updated)
        {
            AvatarError = AvatarViewModel.UploadErrorMessage(result);
            return RedirectToPage();
        }

        await signInManager.RefreshSignInAsync(user);
        await auditLogger.LogAsync("account", "avatar-updated", user.Id, cancellationToken: ct);
        StatusMessage = "Profilbilden har uppdaterats.";
        return RedirectToPage();
    }

    public async Task<IActionResult> OnPostRemoveAvatarAsync(CancellationToken ct)
    {
        var user = await userManager.GetUserAsync(User);
        if (user is null)
        {
            return RedirectToPage("Login");
        }

        if (await avatarService.RemoveAsync(user.Id, ct))
        {
            await signInManager.RefreshSignInAsync(user);
            await auditLogger.LogAsync("account", "avatar-removed", user.Id, cancellationToken: ct);
        }

        StatusMessage = "Profilbilden har tagits bort.";
        return RedirectToPage();
    }

    private async Task LoadAsync(ApplicationUser user, bool setup2fa)
    {
        UserId = user.Id;
        AvatarVersion = await avatarService.GetVersionAsync(user.Id);
        DisplayName = user.DisplayName;
        Email = user.Email ?? "";
        TwoFactorEnabled = await userManager.GetTwoFactorEnabledAsync(user);

        if (setup2fa && !TwoFactorEnabled)
        {
            var key = await userManager.GetAuthenticatorKeyAsync(user);
            if (string.IsNullOrEmpty(key))
            {
                await userManager.ResetAuthenticatorKeyAsync(user);
                key = await userManager.GetAuthenticatorKeyAsync(user);
            }

            AuthenticatorKey = FormatKey(key!);
            AuthenticatorUri =
                $"otpauth://totp/{Uri.EscapeDataString("dennis.")}:{Uri.EscapeDataString(Email)}?secret={key}&issuer={Uri.EscapeDataString("dennis.")}&digits=6";
        }
    }

    private static string FormatKey(string unformattedKey)
    {
        var result = new StringBuilder();
        for (var i = 0; i < unformattedKey.Length; i += 4)
        {
            result.Append(unformattedKey.AsSpan(i, Math.Min(4, unformattedKey.Length - i))).Append(' ');
        }

        return result.ToString().TrimEnd().ToLowerInvariant();
    }
}

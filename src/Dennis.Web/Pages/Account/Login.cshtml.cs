using System.ComponentModel.DataAnnotations;
using Dennis.Core.Abstractions;
using Dennis.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Dennis.Web.Pages.Account;

[EnableRateLimiting("auth")]
public class LoginModel(
    SignInManager<ApplicationUser> signInManager,
    UserManager<ApplicationUser> userManager,
    IAuditLogger auditLogger) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    [TempData]
    public string? StatusMessage { get; set; }

    public string? ReturnUrl { get; set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Ange din e-postadress.")]
        [EmailAddress(ErrorMessage = "Ogiltig e-postadress.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ange ditt lösenord.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        public bool RememberMe { get; set; } = true;
    }

    public IActionResult OnGet(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            return LocalRedirect("~/");
        }

        ReturnUrl = returnUrl;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? returnUrl = null)
    {
        ReturnUrl = returnUrl;
        if (!ModelState.IsValid)
        {
            return Page();
        }

        // Account state is checked server-side; failures use one generic message to
        // prevent account enumeration.
        var user = await userManager.FindByEmailAsync(Input.Email);
        if (user is null || user.IsDisabled)
        {
            await auditLogger.LogAsync("auth", "login-failed", targetId: null);
            ModelState.AddModelError(string.Empty, "Fel e-postadress eller lösenord.");
            return Page();
        }

        var result = await signInManager.PasswordSignInAsync(user, Input.Password,
            Input.RememberMe, lockoutOnFailure: true);
        if (result.Succeeded)
        {
            user.LastLoginAtUtc = DateTime.UtcNow;
            await userManager.UpdateAsync(user);
            await auditLogger.LogAsync("auth", "login-succeeded", user.Id);
            // Open-redirect protection: only local URLs.
            return LocalRedirect(Url.IsLocalUrl(returnUrl) ? returnUrl! : "~/");
        }

        if (result.RequiresTwoFactor)
        {
            return RedirectToPage("LoginWith2fa", new { returnUrl, rememberMe = Input.RememberMe });
        }

        if (result.IsLockedOut)
        {
            await auditLogger.LogAsync("auth", "login-lockout", user.Id);
            return RedirectToPage("Lockout");
        }

        await auditLogger.LogAsync("auth", "login-failed", user.Id);
        ModelState.AddModelError(string.Empty, "Fel e-postadress eller lösenord.");
        return Page();
    }
}

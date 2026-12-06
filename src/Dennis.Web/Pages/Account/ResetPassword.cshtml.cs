using System.ComponentModel.DataAnnotations;
using Dennis.Core.Abstractions;
using Dennis.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Dennis.Web.Pages.Account;

[EnableRateLimiting("auth")]
public class ResetPasswordModel(
    UserManager<ApplicationUser> userManager,
    IAuditLogger auditLogger) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool Succeeded { get; private set; }

    public class InputModel
    {
        [Required]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Token { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ange ett nytt lösenord.")]
        [DataType(DataType.Password)]
        [MinLength(10, ErrorMessage = "Lösenordet måste vara minst 10 tecken.")]
        public string Password { get; set; } = string.Empty;

        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "Lösenorden matchar inte.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public IActionResult OnGet(string? email, string? token)
    {
        if (string.IsNullOrEmpty(email) || string.IsNullOrEmpty(token))
        {
            return RedirectToPage("Login");
        }

        Input = new InputModel { Email = email, Token = token };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        var user = await userManager.FindByEmailAsync(Input.Email);
        if (user is null || user.IsDisabled)
        {
            // Same generic failure for unknown accounts: no enumeration.
            ModelState.AddModelError(string.Empty, "Länken är ogiltig eller har gått ut. Begär en ny.");
            return Page();
        }

        var result = await userManager.ResetPasswordAsync(user, Input.Token, Input.Password);
        if (!result.Succeeded)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Code switch
                {
                    "InvalidToken" => "Länken är ogiltig eller har gått ut. Begär en ny.",
                    _ => error.Description,
                });
            }

            return Page();
        }

        // The reset link proves mailbox ownership (also used for owner bootstrap).
        if (!user.EmailConfirmed)
        {
            var confirmToken = await userManager.GenerateEmailConfirmationTokenAsync(user);
            await userManager.ConfirmEmailAsync(user, confirmToken);
        }

        // Invalidate all existing sessions after a password reset.
        await userManager.UpdateSecurityStampAsync(user);
        await auditLogger.LogAsync("auth", "password-reset", user.Id);
        Succeeded = true;
        return Page();
    }
}

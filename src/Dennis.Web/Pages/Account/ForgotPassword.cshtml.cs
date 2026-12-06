using System.ComponentModel.DataAnnotations;
using Dennis.Core.Abstractions;
using Dennis.Core.Options;
using Dennis.Infrastructure.Email;
using Dennis.Infrastructure.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.Extensions.Options;

namespace Dennis.Web.Pages.Account;

[EnableRateLimiting("auth")]
public class ForgotPasswordModel(
    UserManager<ApplicationUser> userManager,
    IDennisEmailSender emailSender,
    IOptions<PortalOptions> portalOptions,
    ILogger<ForgotPasswordModel> logger) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public bool Submitted { get; private set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Ange din e-postadress.")]
        [EmailAddress(ErrorMessage = "Ogiltig e-postadress.")]
        public string Email { get; set; } = string.Empty;
    }

    public void OnGet()
    {
    }

    public async Task<IActionResult> OnPostAsync()
    {
        if (!ModelState.IsValid)
        {
            return Page();
        }

        // The response never reveals whether an account exists.
        Submitted = true;

        var user = await userManager.FindByEmailAsync(Input.Email);
        if (user is null || user.IsDisabled || !await userManager.HasPasswordAsync(user))
        {
            return Page();
        }

        try
        {
            var token = await userManager.GeneratePasswordResetTokenAsync(user);
            var baseUrl = portalOptions.Value.PublicBaseUrl.TrimEnd('/');
            var link = $"{baseUrl}/account/reset-password?email={Uri.EscapeDataString(user.Email!)}&token={Uri.EscapeDataString(token)}";
            await emailSender.SendAsync(user.Email!, "Återställ ditt lösenord hos dennis.",
                EmailTemplates.PasswordReset(user.DisplayName, link));
        }
        catch (Exception ex)
        {
            // Do not change the response: that would enable account enumeration.
            logger.LogError(ex, "Failed to send password reset email");
        }

        return Page();
    }
}

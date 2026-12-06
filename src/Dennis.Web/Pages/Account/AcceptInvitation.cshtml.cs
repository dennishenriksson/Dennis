using System.ComponentModel.DataAnnotations;
using Dennis.Core.Entities;
using Dennis.Infrastructure.Identity;
using Dennis.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;

namespace Dennis.Web.Pages.Account;

[EnableRateLimiting("auth")]
public class AcceptInvitationModel(
    InvitationService invitationService,
    SignInManager<ApplicationUser> signInManager) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public Invitation? Invitation { get; private set; }

    public bool TokenInvalid { get; private set; }

    public class InputModel
    {
        [Required]
        public string Token { get; set; } = string.Empty;

        [Required(ErrorMessage = "Välj ett lösenord.")]
        [DataType(DataType.Password)]
        [MinLength(10, ErrorMessage = "Lösenordet måste vara minst 10 tecken.")]
        public string Password { get; set; } = string.Empty;

        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "Lösenorden matchar inte.")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public async Task<IActionResult> OnGetAsync(string? token, CancellationToken ct)
    {
        if (string.IsNullOrEmpty(token))
        {
            return RedirectToPage("Login");
        }

        Invitation = await invitationService.ValidateAsync(token, ct);
        TokenInvalid = Invitation is null;
        Input = new InputModel { Token = token };
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            Invitation = await invitationService.ValidateAsync(Input.Token, ct);
            TokenInvalid = Invitation is null;
            return Page();
        }

        var (result, user) = await invitationService.ConsumeAsync(Input.Token, Input.Password, ct);
        if (!result.Succeeded || user is null)
        {
            foreach (var error in result.Errors)
            {
                ModelState.AddModelError(string.Empty, error.Code switch
                {
                    "InvalidInvitation" => "Inbjudan är ogiltig, har gått ut eller har redan använts.",
                    _ => error.Description,
                });
            }

            Invitation = await invitationService.ValidateAsync(Input.Token, ct);
            TokenInvalid = Invitation is null;
            return Page();
        }

        await signInManager.SignInAsync(user, isPersistent: true);
        return LocalRedirect("~/");
    }
}

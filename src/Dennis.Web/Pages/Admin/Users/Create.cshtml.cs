using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Dennis.Core.Abstractions;
using Dennis.Core.Entities;
using Dennis.Core.Options;
using Dennis.Infrastructure.Data;
using Dennis.Infrastructure.Email;
using Dennis.Infrastructure.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dennis.Web.Pages.Admin.Users;

[EnableRateLimiting("auth")]
public class CreateModel(
    DennisDbContext dbContext,
    InvitationService invitationService,
    IDennisEmailSender emailSender,
    IOptions<PortalOptions> portalOptions,
    ILogger<CreateModel> logger) : PageModel
{
    [BindProperty]
    public InputModel Input { get; set; } = new();

    public IReadOnlyList<PortalApplication> Applications { get; private set; } = [];

    public bool EmailDeliveryFailed { get; private set; }

    public class InputModel
    {
        [Required(ErrorMessage = "Ange en e-postadress.")]
        [EmailAddress(ErrorMessage = "Ogiltig e-postadress.")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Ange ett visningsnamn.")]
        [MaxLength(128)]
        public string DisplayName { get; set; } = string.Empty;

        public List<string> ApplicationKeys { get; set; } = [];
    }

    public async Task OnGetAsync(CancellationToken ct)
    {
        await LoadAsync(ct);
    }

    public async Task<IActionResult> OnPostAsync(CancellationToken ct)
    {
        if (!ModelState.IsValid)
        {
            await LoadAsync(ct);
            return Page();
        }

        var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
        var result = await invitationService.CreateAsync(Input.Email, Input.DisplayName,
            Input.ApplicationKeys, currentUserId, ct);
        if (!result.Succeeded || result.Invitation is null || result.RawToken is null)
        {
            ModelState.AddModelError(string.Empty,
                result.Error ?? "Inbjudan kunde inte skapas.");
            await LoadAsync(ct);
            return Page();
        }

        var baseUrl = portalOptions.Value.PublicBaseUrl.TrimEnd('/');
        var link = $"{baseUrl}/account/invitation?token={Uri.EscapeDataString(result.RawToken)}";
        try
        {
            await emailSender.SendAsync(result.Invitation.Email, "Du är inbjuden till dennis.",
                EmailTemplates.Invitation(result.Invitation.DisplayName, link,
                    portalOptions.Value.InvitationLifetimeHours), ct);
        }
        catch (Exception ex)
        {
            // Never log or display the token itself.
            logger.LogError(ex, "Failed to deliver invitation email");
            EmailDeliveryFailed = true;
            await LoadAsync(ct);
            return Page();
        }

        TempData["StatusMessage"] = $"Inbjudan skickades till {result.Invitation.Email}.";
        return RedirectToPage("Index");
    }

    private async Task LoadAsync(CancellationToken ct)
    {
        Applications = await dbContext.Applications.AsNoTracking()
            .Where(a => a.IsEnabled)
            .OrderBy(a => a.DisplayOrder)
            .ToListAsync(ct);
    }
}

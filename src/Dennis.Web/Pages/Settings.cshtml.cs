using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Dennis.Web.Pages;

public class SettingsModel : PageModel
{
    public string CurrentCulture { get; private set; } = "sv-SE";

    public void OnGet()
    {
        CurrentCulture = HttpContext.Features.Get<IRequestCultureFeature>()?
            .RequestCulture.UICulture.Name ?? "sv-SE";
    }

    public IActionResult OnPostCulture(string culture)
    {
        string[] supported = ["sv-SE", "en-US"];
        if (supported.Contains(culture))
        {
            Response.Cookies.Append(
                CookieRequestCultureProvider.DefaultCookieName,
                CookieRequestCultureProvider.MakeCookieValue(new RequestCulture(culture)),
                new CookieOptions
                {
                    Expires = DateTimeOffset.UtcNow.AddYears(1),
                    HttpOnly = false,
                    SameSite = SameSiteMode.Lax,
                    Secure = Request.IsHttps,
                });
        }

        return RedirectToPage();
    }
}

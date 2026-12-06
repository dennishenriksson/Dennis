using Dennis.Core.Abstractions;
using Dennis.Core.Options;
using Dennis.Infrastructure.Data;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace Dennis.Web.Pages.Admin.Integrations;

public class IndexModel(
    IElevenLabsClient elevenLabs,
    IOptions<ElevenLabsOptions> elevenLabsOptions,
    IOptions<EmailOptions> emailOptions,
    DennisDbContext dbContext,
    IWebHostEnvironment environment) : PageModel
{
    public bool ElevenLabsConfigured { get; private set; }

    public bool ElevenLabsHealthy { get; private set; }

    public string ElevenLabsStatus { get; private set; } = string.Empty;

    public bool LiveEnabled { get; private set; }

    public bool EmailEnabled { get; private set; }

    public string EmailStatus { get; private set; } = string.Empty;

    public bool DatabaseHealthy { get; private set; }

    public string EnvironmentName { get; private set; } = string.Empty;

    public async Task OnGetAsync(CancellationToken ct)
    {
        EnvironmentName = environment.EnvironmentName;

        ElevenLabsConfigured = elevenLabs.IsConfigured;
        LiveEnabled = elevenLabsOptions.Value.LiveConversationsEnabled;
        (ElevenLabsHealthy, ElevenLabsStatus) = await elevenLabs.CheckHealthAsync(ct);

        EmailEnabled = emailOptions.Value.Enabled;
        EmailStatus = environment.IsDevelopment() && !EmailEnabled
            ? "Utvecklingsläge – e-post skrivs till App_Data/dev-emails."
            : EmailEnabled
                ? $"SMTP via {emailOptions.Value.Host}."
                : "Inte konfigurerad. Inbjudningar och lösenordsåterställning via e-post fungerar inte.";

        DatabaseHealthy = await dbContext.Database.CanConnectAsync(ct);
    }
}

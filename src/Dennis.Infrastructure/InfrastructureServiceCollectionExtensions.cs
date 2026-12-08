using Dennis.Core.Abstractions;
using Dennis.Core.Options;
using Dennis.Infrastructure.Data;
using Dennis.Infrastructure.ElevenLabs;
using Dennis.Infrastructure.Email;
using Dennis.Infrastructure.Services;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;

namespace Dennis.Infrastructure;

public static class InfrastructureServiceCollectionExtensions
{
    public static IServiceCollection AddDennisInfrastructure(this IServiceCollection services,
        IConfiguration configuration, IHostEnvironment environment)
    {
        services.Configure<PortalOptions>(configuration.GetSection(PortalOptions.SectionName));
        services.Configure<EmailOptions>(configuration.GetSection(EmailOptions.SectionName));
        services.Configure<ElevenLabsOptions>(configuration.GetSection(ElevenLabsOptions.SectionName));
        services.Configure<UsageLimitOptions>(configuration.GetSection(UsageLimitOptions.SectionName));

        var connectionString = configuration.GetConnectionString("DefaultConnection")
            ?? throw new InvalidOperationException("ConnectionStrings:DefaultConnection is not configured.");

        services.AddDbContext<DennisDbContext>(o => o.UseSqlServer(connectionString));

        services.AddScoped<IAuditLogger, AuditLogger>();
        services.AddScoped<InvitationService>();
        services.AddScoped<ApplicationAccessService>();
        services.AddScoped<OwnerBootstrapper>();
        services.AddScoped<UserAvatarService>();

        if (environment.IsDevelopment() && !configuration.GetValue<bool>("Email:Enabled"))
        {
            services.AddScoped<IDennisEmailSender, FileEmailSender>();
        }
        else
        {
            services.AddScoped<IDennisEmailSender, SmtpEmailSender>();
        }

        services.AddHttpClient<IElevenLabsClient, ElevenLabsClient>((provider, client) =>
        {
            var options = configuration.GetSection(ElevenLabsOptions.SectionName).Get<ElevenLabsOptions>()
                ?? new ElevenLabsOptions();
            client.BaseAddress = new Uri(options.BaseUrl);
            client.Timeout = TimeSpan.FromSeconds(options.TimeoutSeconds);
            if (!string.IsNullOrWhiteSpace(options.ApiKey))
            {
                client.DefaultRequestHeaders.Add("xi-api-key", options.ApiKey);
            }
        });

        return services;
    }
}

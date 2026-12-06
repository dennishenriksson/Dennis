using Dennis.Core.Abstractions;
using Dennis.Core.Entities;
using Dennis.Infrastructure.Data;
using Dennis.Infrastructure.Identity;
using Dennis.Modules.FamilyAI.Data;
using Dennis.Modules.FamilyAI.Entities;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Dennis.IntegrationTests;

/// <summary>
/// Boots the real application against a disposable SQL LocalDB database.
/// </summary>
public class DennisWebApplicationFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly string _databaseName = $"Dennis.Test.{Guid.NewGuid():N}";

    public const string OwnerEmail = "owner@test.local";
    public const string OwnerPassword = "OwnerTest!Passw0rd1";
    public const string MemberEmail = "member@test.local";
    public const string MemberPassword = "MemberTest!Passw0rd1";
    public const string OutsiderEmail = "outsider@test.local";
    public const string OutsiderPassword = "OutsiderTest!Passw0rd1";

    public CapturingEmailSender Emails { get; } = new();

    public Guid PersonalityId { get; private set; }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection",
            $"Server=(localdb)\\MSSQLLocalDB;Database={_databaseName};Trusted_Connection=True;MultipleActiveResultSets=true");
        builder.UseSetting("Portal:OwnerEmail", OwnerEmail);
        builder.UseSetting("Portal:OwnerBootstrapPassword", OwnerPassword);
        builder.UseSetting("Portal:PublicBaseUrl", "https://localhost");
        builder.UseSetting("FamilyAI:UseMockChat", "true");
        builder.UseSetting("RateLimits:AuthPermitLimit", "1000");
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDennisEmailSender>();
            services.AddSingleton<IDennisEmailSender>(Emails);
        });
    }

    public async Task InitializeAsync()
    {
        // Building a client boots the host, runs migrations and the owner bootstrap.
        _ = CreateClient();

        using var scope = Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var dbContext = scope.ServiceProvider.GetRequiredService<DennisDbContext>();
        var familyAi = scope.ServiceProvider.GetRequiredService<FamilyAiDbContext>();

        // Regular member with Family AI access.
        var member = new ApplicationUser
        {
            UserName = MemberEmail,
            Email = MemberEmail,
            DisplayName = "Medlem",
            EmailConfirmed = true,
        };
        (await userManager.CreateAsync(member, MemberPassword)).ThrowIfFailed();

        // Regular user WITHOUT Family AI access.
        var outsider = new ApplicationUser
        {
            UserName = OutsiderEmail,
            Email = OutsiderEmail,
            DisplayName = "Utanför",
            EmailConfirmed = true,
        };
        (await userManager.CreateAsync(outsider, OutsiderPassword)).ThrowIfFailed();

        var app = await dbContext.Applications.SingleAsync(a => a.Key == "family-ai");
        dbContext.UserApplications.Add(new UserApplication { UserId = member.Id, ApplicationId = app.Id });
        await dbContext.SaveChangesAsync();

        var personality = new AiPersonality
        {
            Name = "Testra",
            Initials = "TE",
            Interests = "test",
            IsEnabled = true,
        };
        familyAi.Personalities.Add(personality);
        await familyAi.SaveChangesAsync();
        PersonalityId = personality.Id;
    }

    public new async Task DisposeAsync()
    {
        try
        {
            using var scope = Services.CreateScope();
            var dbContext = scope.ServiceProvider.GetRequiredService<DennisDbContext>();
            await dbContext.Database.EnsureDeletedAsync();
        }
        finally
        {
            await base.DisposeAsync();
        }
    }
}

public static class IdentityResultExtensions
{
    public static void ThrowIfFailed(this IdentityResult result)
    {
        if (!result.Succeeded)
        {
            throw new InvalidOperationException(
                string.Join("; ", result.Errors.Select(e => $"{e.Code}: {e.Description}")));
        }
    }
}

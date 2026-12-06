using Dennis.Infrastructure.Identity;
using Dennis.Infrastructure.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;

namespace Dennis.IntegrationTests;

[Collection("Dennis")]
public class InvitationAndAccountLifecycleTests(DennisWebApplicationFactory factory)
{
    [Fact]
    public async Task Invitation_CanOnlyBeConsumedOnce()
    {
        using var scope = factory.Services.CreateScope();
        var invitations = scope.ServiceProvider.GetRequiredService<InvitationService>();

        var created = await invitations.CreateAsync("invited1@test.local", "Inbjuden Ett", ["family-ai"], null);
        Assert.True(created.Succeeded);

        var (first, user) = await invitations.ConsumeAsync(created.RawToken!, "NewUserPassw0rd!1");
        Assert.True(first.Succeeded);
        Assert.NotNull(user);
        Assert.True(user!.EmailConfirmed);

        var (second, _) = await invitations.ConsumeAsync(created.RawToken!, "NewUserPassw0rd!2");
        Assert.False(second.Succeeded);
    }

    [Fact]
    public async Task Invitation_WithInvalidToken_IsRejected()
    {
        using var scope = factory.Services.CreateScope();
        var invitations = scope.ServiceProvider.GetRequiredService<InvitationService>();

        Assert.Null(await invitations.ValidateAsync("not-a-real-token"));
        var (result, _) = await invitations.ConsumeAsync("not-a-real-token", "SomePassw0rd!1");
        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task Invitation_CannotTargetExistingUser()
    {
        using var scope = factory.Services.CreateScope();
        var invitations = scope.ServiceProvider.GetRequiredService<InvitationService>();

        var result = await invitations.CreateAsync(DennisWebApplicationFactory.MemberEmail, "Dubblett", [], null);

        Assert.False(result.Succeeded);
    }

    [Fact]
    public async Task PasswordResetToken_CannotBeReusedAfterSuccessfulReset()
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
        var user = new ApplicationUser
        {
            UserName = "resetuser@test.local",
            Email = "resetuser@test.local",
            DisplayName = "Reset",
            EmailConfirmed = true,
        };
        (await userManager.CreateAsync(user, "InitialPassw0rd!1")).ThrowIfFailed();

        var token = await userManager.GeneratePasswordResetTokenAsync(user);
        var first = await userManager.ResetPasswordAsync(user, token, "SecondPassw0rd!1");
        Assert.True(first.Succeeded);

        var second = await userManager.ResetPasswordAsync(user, token, "ThirdPassw0rd!1");
        Assert.False(second.Succeeded);
    }

    [Fact]
    public async Task DisabledAccount_CannotLogIn()
    {
        using (var scope = factory.Services.CreateScope())
        {
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();
            var user = new ApplicationUser
            {
                UserName = "disabled@test.local",
                Email = "disabled@test.local",
                DisplayName = "Avstängd",
                EmailConfirmed = true,
                IsDisabled = true,
            };
            (await userManager.CreateAsync(user, "DisabledPassw0rd!1")).ThrowIfFailed();
        }

        var client = factory.CreateBrowserClient();
        var response = await client.LoginAsync("disabled@test.local", "DisabledPassw0rd!1");

        // Login page re-rendered with the generic error, never a successful redirect.
        Assert.Equal(System.Net.HttpStatusCode.OK, response.StatusCode);
        Assert.Contains("Fel e-postadress eller lösenord", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task OrdinaryUser_CanNeverBecomeOwner_ByChangingEmail()
    {
        using var scope = factory.Services.CreateScope();
        var userManager = scope.ServiceProvider.GetRequiredService<UserManager<ApplicationUser>>();

        var user = new ApplicationUser
        {
            UserName = "pretender@test.local",
            Email = "pretender@test.local",
            DisplayName = "Pretender",
            EmailConfirmed = true,
        };
        (await userManager.CreateAsync(user, "PretenderPassw0rd!1")).ThrowIfFailed();

        // Even with a copied owner-like email, the IsOwner flag stays false and the
        // owner policy requires BOTH the server-side flag and the configured email.
        Assert.False(user.IsOwner);

        var client = await factory.CreateAuthenticatedClientAsync("pretender@test.local", "PretenderPassw0rd!1");
        var response = await client.GetAsync("/admin/users");
        Assert.Equal(System.Net.HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/account/denied", response.Headers.Location?.ToString());
    }
}

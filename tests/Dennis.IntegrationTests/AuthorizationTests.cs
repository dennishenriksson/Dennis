using System.Net;
using System.Net.Http.Json;

namespace Dennis.IntegrationTests;

[Collection("Dennis")]
public class AuthorizationTests(DennisWebApplicationFactory factory)
{
    [Fact]
    public async Task RegularUser_CannotAccessAdministration()
    {
        var client = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.MemberEmail, DennisWebApplicationFactory.MemberPassword);

        foreach (var url in new[] { "/admin/users", "/admin/users/create", "/admin/audit", "/admin/integrations" })
        {
            var response = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/account/denied", response.Headers.Location?.ToString());
        }
    }

    [Fact]
    public async Task RegularUser_CannotInviteUsers_ServerSide()
    {
        var client = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.MemberEmail, DennisWebApplicationFactory.MemberPassword);

        // POST directly to the endpoint, bypassing any hidden UI.
        var response = await client.PostAsync("/admin/users/create",
            new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["Input.Email"] = "sneaky@test.local",
                ["Input.DisplayName"] = "Sneaky",
            }));

        Assert.True(response.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.BadRequest);
        if (response.StatusCode == HttpStatusCode.Redirect)
        {
            Assert.Contains("/account/denied", response.Headers.Location?.ToString());
        }
    }

    [Fact]
    public async Task Owner_CanAccessAdministration()
    {
        var client = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.OwnerEmail, DennisWebApplicationFactory.OwnerPassword);

        foreach (var url in new[] { "/admin/users", "/admin/audit", "/admin/integrations" })
        {
            var response = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        }
    }

    [Fact]
    public async Task UserWithAccess_CanOpenFamilyAi()
    {
        var client = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.MemberEmail, DennisWebApplicationFactory.MemberPassword);

        var response = await client.GetAsync("/apps/family-ai");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task UserWithoutAccess_IsRejectedFromFamilyAi_PagesAndApi()
    {
        var client = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.OutsiderEmail, DennisWebApplicationFactory.OutsiderPassword);

        var page = await client.GetAsync("/apps/family-ai");
        Assert.Equal(HttpStatusCode.Redirect, page.StatusCode);
        Assert.Contains("/account/denied", page.Headers.Location?.ToString());

        var api = await client.GetAsync("/apps/family-ai/api/conversations");
        Assert.NotEqual(HttpStatusCode.OK, api.StatusCode);
    }

    [Fact]
    public async Task RegularUser_CannotManagePersonalities()
    {
        var client = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.MemberEmail, DennisWebApplicationFactory.MemberPassword);

        var response = await client.GetAsync("/apps/family-ai/personalities");

        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Contains("/account/denied", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task LiveSessionCredentials_RequireAuthenticationAndAccess()
    {
        // Anonymous: rejected outright.
        var anonymous = factory.CreateBrowserClient();
        var anonymousResponse = await anonymous.PostAsJsonAsync("/apps/family-ai/api/live/session",
            new { personalityId = factory.PersonalityId });
        Assert.True(anonymousResponse.StatusCode is HttpStatusCode.Redirect or HttpStatusCode.Unauthorized);

        // Authorized user without configured ElevenLabs: service unavailable, never credentials.
        var member = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.MemberEmail, DennisWebApplicationFactory.MemberPassword);
        await member.AddCsrfHeaderAsync();
        var memberResponse = await member.PostAsJsonAsync("/apps/family-ai/api/live/session",
            new { personalityId = factory.PersonalityId });
        Assert.Equal(HttpStatusCode.ServiceUnavailable, memberResponse.StatusCode);
    }
}

using System.Net;

namespace Dennis.IntegrationTests;

[Collection("Dennis")]
public class AuthenticationTests(DennisWebApplicationFactory factory)
{
    [Fact]
    public async Task AnonymousUser_IsRedirectedToLogin_FromPrivatePages()
    {
        var client = factory.CreateBrowserClient();

        foreach (var url in new[] { "/", "/settings", "/account/profile", "/apps/family-ai", "/admin/users" })
        {
            var response = await client.GetAsync(url);
            Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
            Assert.Contains("/account/login", response.Headers.Location?.ToString());
        }
    }

    [Fact]
    public async Task PublicRegistration_DoesNotExist()
    {
        var client = factory.CreateBrowserClient();

        foreach (var url in new[] { "/account/register", "/Identity/Account/Register", "/register" })
        {
            var get = await client.GetAsync(url);
            // Either not found, or redirected to login — never a registration form.
            Assert.True(get.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Redirect,
                $"{url} returned {get.StatusCode}");

            var post = await client.PostAsync(url, new FormUrlEncodedContent([]));
            Assert.True(post.StatusCode is HttpStatusCode.NotFound or HttpStatusCode.Redirect
                or HttpStatusCode.BadRequest or HttpStatusCode.MethodNotAllowed,
                $"POST {url} returned {post.StatusCode}");
        }
    }

    [Fact]
    public async Task Login_Succeeds_ForValidUser()
    {
        var client = await factory.CreateAuthenticatedClientAsync(
            DennisWebApplicationFactory.MemberEmail, DennisWebApplicationFactory.MemberPassword);

        var home = await client.GetAsync("/");
        Assert.Equal(HttpStatusCode.OK, home.StatusCode);
    }

    [Fact]
    public async Task Login_Fails_WithWrongPassword_WithGenericError()
    {
        var client = factory.CreateBrowserClient();

        var known = await client.LoginAsync(DennisWebApplicationFactory.MemberEmail, "WrongPassword123!");
        var unknown = await client.LoginAsync("doesnotexist@test.local", "WrongPassword123!");

        Assert.Equal(HttpStatusCode.OK, known.StatusCode);
        Assert.Equal(HttpStatusCode.OK, unknown.StatusCode);
        var knownHtml = await known.Content.ReadAsStringAsync();
        var unknownHtml = await unknown.Content.ReadAsStringAsync();
        // Same generic message for both: no account enumeration.
        Assert.Contains("Fel e-postadress eller lösenord", knownHtml);
        Assert.Contains("Fel e-postadress eller lösenord", unknownHtml);
    }

    [Fact]
    public async Task ForgotPassword_DoesNotRevealWhetherAccountExists()
    {
        var client = factory.CreateBrowserClient();

        async Task<string> SubmitAsync(string email)
        {
            var token = await client.GetAntiforgeryTokenAsync("/account/forgot-password");
            var response = await client.PostAsync("/account/forgot-password",
                new FormUrlEncodedContent(new Dictionary<string, string>
                {
                    ["Input.Email"] = email,
                    ["__RequestVerificationToken"] = token,
                }));
            Assert.Equal(HttpStatusCode.OK, response.StatusCode);
            return await response.Content.ReadAsStringAsync();
        }

        var existing = await SubmitAsync(DennisWebApplicationFactory.MemberEmail);
        var missing = await SubmitAsync("unknown-account@test.local");

        Assert.Contains("har vi skickat", existing);
        Assert.Contains("har vi skickat", missing);
    }

    [Fact]
    public async Task HealthEndpoint_IsAnonymous()
    {
        var client = factory.CreateBrowserClient();

        var response = await client.GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }
}

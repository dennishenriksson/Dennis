using System.Net;
using System.Net.Http.Headers;
using System.Text.RegularExpressions;

namespace Dennis.IntegrationTests;

/// <summary>HTTP helpers for authenticating through the real login form.</summary>
public static partial class TestClientExtensions
{
    [GeneratedRegex("name=\"__RequestVerificationToken\"[^>]*value=\"([^\"]+)\"")]
    private static partial Regex AntiforgeryRegex();

    public static HttpClient CreateBrowserClient(this DennisWebApplicationFactory factory) =>
        factory.CreateClient(new()
        {
            AllowAutoRedirect = false,
            BaseAddress = new Uri("https://localhost"),
            HandleCookies = true,
        });

    public static async Task<string> GetAntiforgeryTokenAsync(this HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        response.EnsureSuccessStatusCode();
        var html = await response.Content.ReadAsStringAsync();
        var match = AntiforgeryRegex().Match(html);
        Assert.True(match.Success, $"No antiforgery token found on {url}");
        return match.Groups[1].Value;
    }

    public static async Task<HttpResponseMessage> LoginAsync(this HttpClient client, string email, string password)
    {
        var token = await client.GetAntiforgeryTokenAsync("/account/login");
        var response = await client.PostAsync("/account/login", new FormUrlEncodedContent(new Dictionary<string, string>
        {
            ["Input.Email"] = email,
            ["Input.Password"] = password,
            ["Input.RememberMe"] = "true",
            ["__RequestVerificationToken"] = token,
        }));
        return response;
    }

    public static async Task<HttpClient> CreateAuthenticatedClientAsync(this DennisWebApplicationFactory factory,
        string email, string password)
    {
        var client = factory.CreateBrowserClient();
        var response = await client.LoginAsync(email, password);
        Assert.Equal(HttpStatusCode.Redirect, response.StatusCode);
        Assert.Equal("/", response.Headers.Location?.ToString());
        return client;
    }

    /// <summary>Adds the antiforgery header for JSON API calls (token from an authenticated page).</summary>
    public static async Task AddCsrfHeaderAsync(this HttpClient client)
    {
        var html = await client.GetStringAsync("/apps/family-ai");
        var match = Regex.Match(html, "data-csrf=\"([^\"]+)\"");
        Assert.True(match.Success, "No CSRF token found on the Family AI page");
        client.DefaultRequestHeaders.Remove("X-CSRF-TOKEN");
        client.DefaultRequestHeaders.Add("X-CSRF-TOKEN", match.Groups[1].Value);
        client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
    }
}

using Microsoft.Playwright;

namespace Dennis.EndToEndTests;

/// <summary>
/// Browser-based end-to-end tests for core user journeys. Skipped automatically when
/// Playwright browsers are not installed (install with:
/// pwsh tests/Dennis.EndToEndTests/bin/Debug/net10.0/playwright.ps1 install chromium).
/// </summary>
public class CoreJourneyTests(DennisAppFixture app) : IClassFixture<DennisAppFixture>, IAsyncLifetime
{
    private IPlaywright? _playwright;
    private IBrowser? _browser;

    public async Task InitializeAsync()
    {
        _playwright = await Playwright.CreateAsync();
        try
        {
            _browser = await _playwright.Chromium.LaunchAsync();
        }
        catch (PlaywrightException)
        {
            _browser = null; // Browsers not installed: tests will skip.
        }
    }

    public async Task DisposeAsync()
    {
        if (_browser is not null)
        {
            await _browser.DisposeAsync();
        }

        _playwright?.Dispose();
    }

    private async Task<IPage> NewPageAsync(ViewportSize? viewport = null)
    {
        Skip.If(_browser is null, "Playwright browsers are not installed.");
        var context = await _browser!.NewContextAsync(new BrowserNewContextOptions
        {
            BaseURL = app.BaseUrl,
            ViewportSize = viewport ?? new ViewportSize { Width = 1440, Height = 900 },
        });
        return await context.NewPageAsync();
    }

    private async Task LoginAsync(IPage page)
    {
        await page.GotoAsync("/account/login");
        await page.FillAsync("input[name='Input.Email']", DennisAppFixture.OwnerEmail);
        await page.FillAsync("input[name='Input.Password']", DennisAppFixture.OwnerPassword);
        await page.ClickAsync("button[type='submit']");
        await page.WaitForURLAsync($"{app.BaseUrl}/");
    }

    [SkippableFact]
    public async Task DesktopLogin_ReachesDashboard_WithApplicationCard()
    {
        var page = await NewPageAsync();

        await LoginAsync(page);

        await page.Locator(".dashboard-greeting h1").WaitForAsync();
        Assert.Contains("Dennis", await page.Locator(".dashboard-greeting h1").InnerTextAsync());
        Assert.True(await page.Locator(".app-card", new() { HasTextString = "Family AI" }).IsVisibleAsync());
    }

    [SkippableFact]
    public async Task MobileLogin_Works_WithoutHorizontalScrolling()
    {
        var page = await NewPageAsync(new ViewportSize { Width = 390, Height = 844 });

        await LoginAsync(page);

        var scrollWidth = await page.EvaluateAsync<int>("document.documentElement.scrollWidth");
        var clientWidth = await page.EvaluateAsync<int>("document.documentElement.clientWidth");
        Assert.True(scrollWidth <= clientWidth, $"Horizontal overflow: {scrollWidth} > {clientWidth}");
    }

    [SkippableFact]
    public async Task ThemeToggle_SwitchesTheme_AndPersists()
    {
        var page = await NewPageAsync();
        await LoginAsync(page);

        await page.ClickAsync("#theme-cycle"); // system -> light
        await page.ClickAsync("#theme-cycle"); // light -> dark
        Assert.Equal("dark", await page.GetAttributeAsync("html", "data-theme"));

        await page.ReloadAsync();
        Assert.Equal("dark", await page.GetAttributeAsync("html", "data-theme"));
    }

    [SkippableFact]
    public async Task FamilyAi_MockedConversationFlow_Works()
    {
        var page = await NewPageAsync();
        await LoginAsync(page);

        // Create a personality if none exists (owner-only administration).
        await page.GotoAsync("/apps/family-ai/personalities/edit");
        await page.FillAsync("input[name='Input.Name']", "E2E-Botten");
        await page.ClickAsync("form.form-grid button.btn-primary");
        await page.WaitForURLAsync("**/personalities");

        await page.GotoAsync("/apps/family-ai");
        await page.ClickAsync(".fa-personality");
        await page.ClickAsync("#fa-start");
        await page.Locator("#fa-chat:not([hidden])").WaitForAsync();

        await page.FillAsync("#fa-input-text", "Hej!");
        await page.ClickAsync("#fa-send");
        await page.Locator(".msg-ai .msg-content").First.WaitForAsync(new() { Timeout = 15000 });

        var reply = await page.Locator(".msg-ai .msg-content").First.InnerTextAsync();
        Assert.Contains("simulerat", reply, StringComparison.OrdinalIgnoreCase);
    }

    [SkippableFact]
    public async Task AnonymousUser_SeesLoginPage()
    {
        var page = await NewPageAsync();

        await page.GotoAsync("/");

        await page.WaitForURLAsync("**/account/login**");
        Assert.True(await page.Locator("button[type='submit']").IsVisibleAsync());
    }
}

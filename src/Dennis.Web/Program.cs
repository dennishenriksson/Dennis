using System.Globalization;
using System.Threading.RateLimiting;
using Dennis.Core.Modules;
using Dennis.Core.Security;
using Dennis.Infrastructure;
using Dennis.Infrastructure.Data;
using Dennis.Infrastructure.Identity;
using Dennis.Infrastructure.Services;
using Dennis.Modules.FamilyAI;
using Dennis.Modules.FamilyAI.Data;
using Dennis.Web.Security;
using Dennis.Web.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ---------------------------------------------------------------------------
// Modules (explicit registration — no runtime plugin loading)
// ---------------------------------------------------------------------------
var modules = new List<IDennisModule> { new FamilyAiModule() };

// ---------------------------------------------------------------------------
// Production configuration validation: fail fast on missing security config.
// ---------------------------------------------------------------------------
if (builder.Environment.IsProduction())
{
    string[] required =
    [
        "ConnectionStrings:DefaultConnection",
        "Portal:OwnerEmail",
        "Portal:PublicBaseUrl",
    ];
    var missing = required.Where(key => string.IsNullOrWhiteSpace(builder.Configuration[key])).ToList();
    if (missing.Count > 0)
    {
        throw new InvalidOperationException(
            $"Missing required production configuration: {string.Join(", ", missing)}. " +
            "Configure these as environment variables (see docs/DEPLOYMENT.md).");
    }
}

// ---------------------------------------------------------------------------
// Infrastructure + modules
// ---------------------------------------------------------------------------
builder.Services.AddDennisInfrastructure(builder.Configuration, builder.Environment);
foreach (var module in modules)
{
    module.ConfigureServices(builder.Services);
}

builder.Services.AddSingleton<IEnumerable<IDennisModule>>(modules);

// ---------------------------------------------------------------------------
// Identity
// ---------------------------------------------------------------------------
builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(options =>
    {
        options.User.RequireUniqueEmail = true;
        options.SignIn.RequireConfirmedEmail = true;
        options.Password.RequiredLength = 10;
        options.Password.RequireNonAlphanumeric = false;
        options.Password.RequireUppercase = true;
        options.Password.RequireLowercase = true;
        options.Password.RequireDigit = true;
        options.Lockout.AllowedForNewUsers = true;
        options.Lockout.MaxFailedAccessAttempts = 5;
        options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(15);
    })
    .AddEntityFrameworkStores<DennisDbContext>()
    .AddClaimsPrincipalFactory<DennisClaimsPrincipalFactory>()
    .AddDefaultTokenProviders();

var persistentLoginDays = builder.Configuration.GetValue("Portal:PersistentLoginDays", 90);
builder.Services.ConfigureApplicationCookie(options =>
{
    options.LoginPath = "/account/login";
    options.LogoutPath = "/account/logout";
    options.AccessDeniedPath = "/account/denied";
    options.ExpireTimeSpan = TimeSpan.FromDays(persistentLoginDays);
    options.SlidingExpiration = true;
    options.Cookie.Name = "dennis.auth";
    options.Cookie.HttpOnly = true;
    options.Cookie.SameSite = SameSiteMode.Lax;
    options.Cookie.SecurePolicy = CookieSecurePolicy.SameAsRequest;
});

// Short validation interval: disabling a user or revoking sessions takes effect quickly.
builder.Services.Configure<SecurityStampValidatorOptions>(options =>
{
    options.ValidationInterval = TimeSpan.FromMinutes(5);
});

// ---------------------------------------------------------------------------
// Authorization
// ---------------------------------------------------------------------------
builder.Services.AddSingleton<IAuthorizationPolicyProvider, DennisPolicyProvider>();
builder.Services.AddScoped<IAuthorizationHandler, AppAccessHandler>();
builder.Services.AddSingleton<IAuthorizationHandler, OwnerRequirementHandler>();
builder.Services.AddAuthorization(options =>
{
    options.AddPolicy(AuthorizationConstants.PortalOwnerPolicy,
        policy => policy.RequireAuthenticatedUser().AddRequirements(new OwnerRequirement()));

    // Private by default: every endpoint requires authentication unless explicitly anonymous.
    options.FallbackPolicy = new AuthorizationPolicyBuilder()
        .RequireAuthenticatedUser()
        .Build();
});

// ---------------------------------------------------------------------------
// Antiforgery (JSON APIs send the token via header)
// ---------------------------------------------------------------------------
builder.Services.AddAntiforgery(options =>
{
    options.HeaderName = "X-CSRF-TOKEN";
    options.Cookie.Name = "dennis.csrf";
});

// ---------------------------------------------------------------------------
// Rate limiting for authentication-sensitive endpoints
// ---------------------------------------------------------------------------
var authPermitLimit = builder.Configuration.GetValue("RateLimits:AuthPermitLimit", 10);
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.AddPolicy("auth", context =>
        RateLimitPartition.GetFixedWindowLimiter(
            context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions
            {
                PermitLimit = authPermitLimit,
                Window = TimeSpan.FromMinutes(1),
                QueueLimit = 0,
            }));
});

// ---------------------------------------------------------------------------
// Localization (Swedish default, English prepared)
// ---------------------------------------------------------------------------
builder.Services.AddLocalization(options => options.ResourcesPath = "Localization");
// Render Swedish characters (å/ä/ö) literally instead of as HTML entities.
builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(options =>
{
    options.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(
        System.Text.Unicode.UnicodeRanges.BasicLatin,
        System.Text.Unicode.UnicodeRanges.Latin1Supplement,
        System.Text.Unicode.UnicodeRanges.LatinExtendedA,
        System.Text.Unicode.UnicodeRanges.GeneralPunctuation);
});
var supportedCultures = new[] { new CultureInfo("sv-SE"), new CultureInfo("en-US") };
builder.Services.Configure<RequestLocalizationOptions>(options =>
{
    options.DefaultRequestCulture = new RequestCulture("sv-SE");
    options.SupportedCultures = supportedCultures;
    options.SupportedUICultures = supportedCultures;
    options.RequestCultureProviders = [new CookieRequestCultureProvider()];
});

// ---------------------------------------------------------------------------
// Data Protection: persistent key ring surviving restarts/recycles/deployments
// ---------------------------------------------------------------------------
var dataProtection = builder.Services.AddDataProtection()
    .SetApplicationName("dennis-portal");
var keyPath = builder.Configuration["DataProtection:KeyPath"];
if (!string.IsNullOrWhiteSpace(keyPath))
{
    dataProtection.PersistKeysToFileSystem(new DirectoryInfo(keyPath));
}
else
{
    dataProtection.PersistKeysToDbContext<DennisDbContext>();
}

// ---------------------------------------------------------------------------
// Razor Pages
// ---------------------------------------------------------------------------
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/Admin", AuthorizationConstants.PortalOwnerPolicy);
    options.Conventions.AllowAnonymousToPage("/Account/Login");
    options.Conventions.AllowAnonymousToPage("/Account/LoginWith2fa");
    options.Conventions.AllowAnonymousToPage("/Account/ForgotPassword");
    options.Conventions.AllowAnonymousToPage("/Account/ResetPassword");
    options.Conventions.AllowAnonymousToPage("/Account/AcceptInvitation");
    options.Conventions.AllowAnonymousToPage("/Account/Denied");
    options.Conventions.AllowAnonymousToPage("/Account/Lockout");
    options.Conventions.AllowAnonymousToPage("/Error");

    foreach (var module in modules)
    {
        module.ConfigureRazorPages(options);
    }
}).AddMvcOptions(options =>
{
    // Optional fields are explicit: we rely on [Required] attributes, not
    // implicit non-nullable reference type validation.
    options.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;
    options.ModelMetadataDetailsProviders.Add(new KeepEmptyStringsMetadataProvider());
});

builder.Services.AddHealthChecks();

var app = builder.Build();

// ---------------------------------------------------------------------------
// Pipeline
// ---------------------------------------------------------------------------
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/Error");
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseMiddleware<SecurityHeadersMiddleware>();
app.UseStaticFiles();
app.UseRouting();
app.UseRequestLocalization();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapRazorPages();
app.MapHealthChecks("/health").AllowAnonymous();

// Profile pictures: visible to the user themselves and to the portal owner only.
app.MapGet("/account/avatar/{userId}", async (string userId, HttpContext context,
    UserAvatarService avatarService, IAuthorizationService authorizationService, CancellationToken ct) =>
{
    var currentUserId = context.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
    if (currentUserId != userId
        && !(await authorizationService.AuthorizeAsync(context.User, AuthorizationConstants.PortalOwnerPolicy)).Succeeded)
    {
        return Results.NotFound();
    }

    var avatar = await avatarService.GetAsync(userId, ct);
    if (avatar is null)
    {
        return Results.NotFound();
    }

    // Versioned URLs (?v=ticks) never change content, so they can be cached privately for long.
    context.Response.Headers.CacheControl = context.Request.Query.ContainsKey("v")
        ? "private, max-age=31536000, immutable"
        : "private, no-cache";
    return Results.File(avatar.Data, avatar.ContentType);
});

foreach (var module in modules)
{
    module.MapEndpoints(app);
}

// ---------------------------------------------------------------------------
// Startup tasks: migrations (non-production), catalog sync, owner bootstrap
// ---------------------------------------------------------------------------
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var dbContext = services.GetRequiredService<DennisDbContext>();
    var familyAiDbContext = services.GetRequiredService<FamilyAiDbContext>();

    if (!app.Environment.IsProduction())
    {
        // Production schema changes are applied through reviewed idempotent scripts
        // (docs/DEPLOYMENT.md) — never automatically at startup.
        await dbContext.Database.MigrateAsync();
        await familyAiDbContext.Database.MigrateAsync();
    }

    await ModuleCatalogSynchronizer.SynchronizeAsync(dbContext, modules);
    await services.GetRequiredService<OwnerBootstrapper>().BootstrapAsync();
}

app.Run();

// Exposed for integration tests (WebApplicationFactory).
public partial class Program;

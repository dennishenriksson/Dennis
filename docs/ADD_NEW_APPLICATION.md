# Dennis — Adding a New Application

A Dennis application ("module") is a Razor Class Library that plugs into the portal through the
`IDennisModule` contract. The portal provides authentication, per-application authorization,
navigation, the design system and the dashboard card — the module owns everything else.

## Steps

### 1. Create the project

```powershell
dotnet new razorclasslib -n Dennis.Modules.MyApp -o src/Dennis.Modules.MyApp -s
dotnet sln Dennis.slnx add src/Dennis.Modules.MyApp
dotnet add src/Dennis.Modules.MyApp reference src/Dennis.Core
dotnet add src/Dennis.Web reference src/Dennis.Modules.MyApp
```

Set `<TargetFramework>net10.0</TargetFramework>` and `<AddRazorSupportForMvc>true</AddRazorSupportForMvc>`.
The module references **only** `Dennis.Core` (never `Dennis.Web` or `Dennis.Infrastructure`).

### 2. Implement the module contract

```csharp
public class MyAppModule : IDennisModule
{
    public const string ModuleKey = "my-app";          // stable forever
    public string Key => ModuleKey;
    public string Name => "My App";
    public string Description => "Short dashboard description.";
    public string Icon => "app";                        // id from wwwroot/icons/sprite.svg
    public string Route => "/apps/my-app";
    public int DisplayOrder => 20;

    public void ConfigureServices(IServiceCollection services)
    {
        // Register the module's own services and (optionally) its own DbContext:
        services.AddDbContext<MyAppDbContext>((provider, options) =>
            options.UseSqlServer(provider.GetRequiredService<IConfiguration>()
                .GetConnectionString("DefaultConnection")!));
    }

    public void ConfigureRazorPages(RazorPagesOptions options)
    {
        var policy = AuthorizationConstants.AppAccessPolicy(ModuleKey);
        options.Conventions.AuthorizeAreaFolder("MyApp", "/", policy);
        options.Conventions.AddAreaPageRoute("MyApp", "/Index", "apps/my-app");
    }

    public void MapEndpoints(IEndpointRouteBuilder endpoints)
    {
        var api = endpoints.MapGroup("/apps/my-app/api")
            .RequireAuthorization(AuthorizationConstants.AppAccessPolicy(ModuleKey));
        // api.MapGet(...) …  add AntiforgeryEndpointFilter to mutating JSON endpoints.
    }
}
```

### 3. Pages

Put pages under `Areas/MyApp/Pages/` with a `_ViewImports.cshtml` (tag helpers) and
`_ViewStart.cshtml` (`Layout = "_Layout";` — the portal layout and design system are inherited).
Use the shared CSS components (`.card`, `.btn`, `.field`, …) from the design system.

### 4. Data

- Own schema per module (e.g. `builder.HasDefaultSchema("myapp")` in the DbContext).
- Own migrations inside the module project:

```powershell
dotnet ef migrations add InitialMyApp --project src/Dennis.Modules.MyApp --startup-project src/Dennis.Web --context MyAppDbContext -o Data/Migrations
```

- If the module needs per-user data, store the Identity user id (`ClaimTypes.NameIdentifier`)
  and filter **every query** on it.

### 5. Register the module (the only portal change)

In `src/Dennis.Web/Program.cs`:

```csharp
var modules = new List<IDennisModule> { new FamilyAiModule(), new MyAppModule() };
```

In non-production environments, add the module DbContext to the startup migration block if it
has one.

That's it. On startup the module is synchronized into the application catalog
(`portal.Applications`); the owner sees it immediately and can assign users under
`/admin/users`. Server-side access enforcement (`AppAccess:my-app`) is automatic for the pages
and endpoints configured above.

### 6. Checklist before shipping

- [ ] Pages and APIs protected by the `AppAccess:<key>` policy (test with an unassigned user).
- [ ] Mutating JSON endpoints validate the antiforgery header.
- [ ] Per-user data isolated at the query level.
- [ ] Swedish UI text; timestamps stored as UTC.
- [ ] Integration tests for the module's authorization boundaries.
- [ ] `docs/` updated if the module introduces external integrations or configuration.

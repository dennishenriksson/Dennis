using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;

namespace Dennis.Core.Modules;

/// <summary>
/// Contract every Dennis application module implements. Modules are registered
/// explicitly in the portal host; there is no runtime plugin loading.
/// </summary>
public interface IDennisModule
{
    /// <summary>Stable, URL-safe identifier (e.g. "family-ai"). Never change after release.</summary>
    string Key { get; }

    /// <summary>Display name shown on the dashboard.</summary>
    string Name { get; }

    /// <summary>Short description shown on the application card.</summary>
    string Description { get; }

    /// <summary>Icon identifier from the portal icon set.</summary>
    string Icon { get; }

    /// <summary>Entry route of the application (e.g. "/apps/family-ai").</summary>
    string Route { get; }

    /// <summary>Dashboard ordering (lower first).</summary>
    int DisplayOrder { get; }

    /// <summary>Registers the module's own services.</summary>
    void ConfigureServices(IServiceCollection services);

    /// <summary>Adds Razor Pages conventions (area routes, authorization).</summary>
    void ConfigureRazorPages(RazorPagesOptions options);

    /// <summary>Maps module API endpoints.</summary>
    void MapEndpoints(IEndpointRouteBuilder endpoints);
}

namespace Dennis.Core.Entities;

/// <summary>An application registered in the portal catalog.</summary>
public class PortalApplication
{
    public int Id { get; set; }

    /// <summary>Stable key matching the module key (e.g. "family-ai").</summary>
    public required string Key { get; set; }

    public required string Name { get; set; }

    public string Description { get; set; } = string.Empty;

    public string Icon { get; set; } = "app";

    public required string Route { get; set; }

    public int DisplayOrder { get; set; }

    public bool IsEnabled { get; set; } = true;

    public DateTime CreatedAtUtc { get; set; } = DateTime.UtcNow;

    public ICollection<UserApplication> UserAssignments { get; set; } = [];
}

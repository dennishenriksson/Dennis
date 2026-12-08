namespace Dennis.Web.Pages.Shared;

/// <summary>Model for the profile picture upload/remove partial; RouteId is set when editing another user.</summary>
public record AvatarEditorViewModel(AvatarViewModel Avatar, string? RouteId = null);

/// <summary>Renders a user's profile picture, or the first letter of their name when none exists.</summary>
public record AvatarViewModel(string UserId, string? DisplayName, long? Version, string CssClass = "")
{
    public string Initial => string.IsNullOrEmpty(DisplayName) ? "?" : DisplayName[..1].ToUpperInvariant();

    public string PixelSize => CssClass switch
    {
        "avatar-sm" => "32",
        "avatar-lg" => "96",
        _ => "42",
    };

    public static long? VersionFromClaims(System.Security.Claims.ClaimsPrincipal user) =>
        long.TryParse(user.FindFirst(Dennis.Web.Security.DennisClaimsPrincipalFactory.AvatarVersionClaimType)?.Value,
            System.Globalization.NumberStyles.None, System.Globalization.CultureInfo.InvariantCulture, out var version)
            ? version
            : null;

    public static string UploadErrorMessage(Dennis.Infrastructure.Services.AvatarUpdateResult result) => result switch
    {
        Dennis.Infrastructure.Services.AvatarUpdateResult.TooLarge => "Bilden är för stor (max 8 MB).",
        Dennis.Infrastructure.Services.AvatarUpdateResult.UserNotFound => "Användaren finns inte.",
        _ => "Filen kunde inte läsas som en bild. Använd PNG, JPEG eller WebP.",
    };
}

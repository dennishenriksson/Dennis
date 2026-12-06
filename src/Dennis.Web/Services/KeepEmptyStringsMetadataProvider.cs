using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace Dennis.Web.Services;

/// <summary>
/// Keeps empty posted strings as empty strings instead of converting them to null,
/// so optional non-nullable string properties bind safely.
/// </summary>
public class KeepEmptyStringsMetadataProvider : IDisplayMetadataProvider
{
    public void CreateDisplayMetadata(DisplayMetadataProviderContext context)
    {
        if (context.Key.MetadataKind == ModelMetadataKind.Property
            && context.Key.ModelType == typeof(string))
        {
            context.DisplayMetadata.ConvertEmptyStringToNull = false;
        }
    }
}

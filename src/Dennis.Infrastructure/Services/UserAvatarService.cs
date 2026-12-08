using Dennis.Core.Entities;
using Dennis.Infrastructure.Data;
using Microsoft.EntityFrameworkCore;
using SkiaSharp;

namespace Dennis.Infrastructure.Services;

public enum AvatarUpdateResult
{
    Updated,
    UserNotFound,
    TooLarge,
    InvalidImage,
}

/// <summary>
/// Stores user profile pictures. Uploads are decoded, orientation-corrected, center-cropped,
/// resized and re-encoded server-side, so the stored image never carries the original bytes or metadata.
/// </summary>
public class UserAvatarService(DennisDbContext dbContext)
{
    public const long MaxUploadBytes = 8 * 1024 * 1024;
    public const int OutputSize = 512;
    public const string OutputContentType = "image/webp";
    private const long MaxSourcePixels = 50_000_000;

    public Task<UserAvatar?> GetAsync(string userId, CancellationToken ct = default) =>
        dbContext.UserAvatars.AsNoTracking().FirstOrDefaultAsync(a => a.UserId == userId, ct);

    /// <summary>Returns the avatar version (UTC ticks) used for cache busting, or null when no avatar exists.</summary>
    public async Task<long?> GetVersionAsync(string userId, CancellationToken ct = default)
    {
        var updated = await dbContext.UserAvatars.AsNoTracking()
            .Where(a => a.UserId == userId)
            .Select(a => (DateTime?)a.UpdatedAtUtc)
            .FirstOrDefaultAsync(ct);
        return updated?.Ticks;
    }

    public async Task<IReadOnlyDictionary<string, long>> GetVersionsAsync(CancellationToken ct = default) =>
        await dbContext.UserAvatars.AsNoTracking()
            .Select(a => new { a.UserId, a.UpdatedAtUtc })
            .ToDictionaryAsync(a => a.UserId, a => a.UpdatedAtUtc.Ticks, ct);

    public async Task<AvatarUpdateResult> SetAsync(string userId, Stream upload, CancellationToken ct = default)
    {
        if (!await dbContext.Users.AnyAsync(u => u.Id == userId, ct))
        {
            return AvatarUpdateResult.UserNotFound;
        }

        using var buffer = new MemoryStream();
        var limited = new byte[81920];
        int read;
        while ((read = await upload.ReadAsync(limited, ct)) > 0)
        {
            if (buffer.Length + read > MaxUploadBytes)
            {
                return AvatarUpdateResult.TooLarge;
            }

            buffer.Write(limited, 0, read);
        }

        var processed = Process(buffer.ToArray());
        if (processed is null)
        {
            return AvatarUpdateResult.InvalidImage;
        }

        var existing = await dbContext.UserAvatars.FirstOrDefaultAsync(a => a.UserId == userId, ct);
        if (existing is null)
        {
            dbContext.UserAvatars.Add(new UserAvatar
            {
                UserId = userId,
                ContentType = OutputContentType,
                Data = processed,
            });
        }
        else
        {
            existing.ContentType = OutputContentType;
            existing.Data = processed;
            existing.UpdatedAtUtc = DateTime.UtcNow;
        }

        await dbContext.SaveChangesAsync(ct);
        return AvatarUpdateResult.Updated;
    }

    public async Task<bool> RemoveAsync(string userId, CancellationToken ct = default) =>
        await dbContext.UserAvatars.Where(a => a.UserId == userId).ExecuteDeleteAsync(ct) > 0;

    /// <summary>
    /// Converts an uploaded PNG/JPEG/WebP into a square WebP of <see cref="OutputSize"/> pixels.
    /// Returns null when the input is not a supported, decodable image.
    /// </summary>
    public static byte[]? Process(byte[] input)
    {
        if (input.Length == 0 || input.Length > MaxUploadBytes)
        {
            return null;
        }

        using var data = SKData.CreateCopy(input);
        using var codec = SKCodec.Create(data);
        if (codec is null
            || codec.EncodedFormat is not (SKEncodedImageFormat.Png or SKEncodedImageFormat.Jpeg or SKEncodedImageFormat.Webp)
            || codec.Info.Width <= 0 || codec.Info.Height <= 0
            || (long)codec.Info.Width * codec.Info.Height > MaxSourcePixels)
        {
            return null;
        }

        var info = new SKImageInfo(codec.Info.Width, codec.Info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var decoded = new SKBitmap(info);
        var decodeResult = codec.GetPixels(info, decoded.GetPixels());
        if (decodeResult is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            return null;
        }

        using var oriented = ApplyOrientation(decoded, codec.EncodedOrigin);
        var side = Math.Min(oriented.Width, oriented.Height);
        var source = SKRect.Create((oriented.Width - side) / 2f, (oriented.Height - side) / 2f, side, side);

        using var surface = SKSurface.Create(new SKImageInfo(OutputSize, OutputSize, SKColorType.Rgba8888, SKAlphaType.Premul));
        var canvas = surface.Canvas;
        canvas.Clear(SKColors.Transparent);
        using (var image = SKImage.FromBitmap(oriented))
        {
            canvas.DrawImage(image, source, SKRect.Create(0, 0, OutputSize, OutputSize),
                new SKSamplingOptions(SKCubicResampler.Mitchell));
        }

        canvas.Flush();
        using var snapshot = surface.Snapshot();
        using var encoded = snapshot.Encode(SKEncodedImageFormat.Webp, 82);
        return encoded?.ToArray();
    }

    private static SKBitmap ApplyOrientation(SKBitmap bitmap, SKEncodedOrigin origin)
    {
        float w = bitmap.Width, h = bitmap.Height;
        var swap = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;

        // Matrices map stored pixels to their displayed position (EXIF orientations 2-8).
        SKMatrix? matrix = origin switch
        {
            SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, w, 0, 1, 0, 0, 0, 1),
            SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, w, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, h, 0, 0, 1),
            SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightTop => new SKMatrix(0, -1, h, 1, 0, 0, 0, 0, 1),
            SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, h, -1, 0, w, 0, 0, 1),
            SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, w, 0, 0, 1),
            _ => null,
        };

        if (matrix is null)
        {
            return bitmap.Copy();
        }

        var result = new SKBitmap(swap ? bitmap.Height : bitmap.Width, swap ? bitmap.Width : bitmap.Height,
            bitmap.ColorType, bitmap.AlphaType);
        using var canvas = new SKCanvas(result);
        canvas.SetMatrix(matrix.Value);
        using var image = SKImage.FromBitmap(bitmap);
        canvas.DrawImage(image, 0, 0, SKSamplingOptions.Default);
        return result;
    }
}

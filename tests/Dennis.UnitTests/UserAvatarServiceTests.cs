using Dennis.Infrastructure.Services;
using SkiaSharp;

namespace Dennis.UnitTests;

public class UserAvatarServiceTests
{
    [Fact]
    public void Process_RejectsNonImageBytes()
    {
        var html = "<html><script>alert(1)</script></html>"u8.ToArray();

        Assert.Null(UserAvatarService.Process(html));
    }

    [Fact]
    public void Process_RejectsUnsupportedImageFormat()
    {
        var gif = "GIF89a"u8.ToArray().Concat(new byte[64]).ToArray();

        Assert.Null(UserAvatarService.Process(gif));
    }

    [Fact]
    public void Process_CenterCropsAndReencodesAsSquareWebp()
    {
        // 300x100 landscape: red | blue | green thirds. A centered square crop keeps only blue.
        using var bitmap = new SKBitmap(300, 100);
        using (var canvas = new SKCanvas(bitmap))
        {
            using var paint = new SKPaint();
            paint.Color = SKColors.Red;
            canvas.DrawRect(0, 0, 100, 100, paint);
            paint.Color = SKColors.Blue;
            canvas.DrawRect(100, 0, 100, 100, paint);
            paint.Color = SKColors.Lime;
            canvas.DrawRect(200, 0, 100, 100, paint);
        }

        using var png = bitmap.Encode(SKEncodedImageFormat.Png, 100);

        var output = UserAvatarService.Process(png.ToArray());

        Assert.NotNull(output);
        using var codec = SKCodec.Create(new MemoryStream(output));
        Assert.Equal(SKEncodedImageFormat.Webp, codec.EncodedFormat);
        Assert.Equal(UserAvatarService.OutputSize, codec.Info.Width);
        Assert.Equal(UserAvatarService.OutputSize, codec.Info.Height);

        using var decoded = SKBitmap.Decode(output);
        foreach (var x in new[] { 5, UserAvatarService.OutputSize / 2, UserAvatarService.OutputSize - 5 })
        {
            var pixel = decoded.GetPixel(x, UserAvatarService.OutputSize / 2);
            Assert.True(pixel.Blue > 200 && pixel.Red < 60 && pixel.Green < 60, $"Unexpected color {pixel} at x={x}");
        }
    }
}

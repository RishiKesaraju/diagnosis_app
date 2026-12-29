using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;
using WoundAI.Core;

namespace WoundAI.Api.Services;

public sealed class ImageQualityService
{
    public ImageQuality Analyze(byte[] bytes)
    {
        using var img = Image.Load<L8>(bytes);
        img.Mutate(x => x.AutoOrient());
        int ow = img.Width, oh = img.Height;
        if (Math.Max(ow, oh) > 512)
            img.Mutate(x => x.Resize(new ResizeOptions { Size = new Size(512, 512), Mode = ResizeMode.Max }));
        var gray = new byte[img.Width * img.Height];
        img.CopyPixelDataTo(gray);
        return ImageQualityAnalyzer.Analyze(gray, img.Width, img.Height, ow, oh);
    }
}

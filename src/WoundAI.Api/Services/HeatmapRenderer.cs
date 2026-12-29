using Microsoft.ML.OnnxRuntime.Tensors;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace WoundAI.Api.Services;

/// <summary>Overlays a class activation map (which regions drove the prediction) on the photo.</summary>
public static class HeatmapRenderer
{
    public static byte[] Render(Image<Rgb24> original, Tensor<float> cam, int classIndex)
    {
        int h = cam.Dimensions[2], w = cam.Dimensions[3];
        var vals = new float[h * w];
        float max = 0;
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                float v = Math.Max(0f, cam[0, classIndex, y, x]);
                vals[y * w + x] = v;
                if (v > max) max = v;
            }

        using var heat = new Image<Rgb24>(w, h);
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                heat[x, y] = Jet(max > 0 ? vals[y * w + x] / max : 0f);

        using var baseImg = original.Clone(c => c.Resize(new ResizeOptions { Size = new Size(512, 512), Mode = ResizeMode.Max }));
        heat.Mutate(c => c.Resize(baseImg.Width, baseImg.Height, KnownResamplers.Bicubic));
        baseImg.Mutate(c => c.DrawImage(heat, 0.45f));

        using var ms = new MemoryStream();
        baseImg.SaveAsPng(ms);
        return ms.ToArray();
    }

    private static Rgb24 Jet(float t)
    {
        static byte C(float v) => (byte)(Math.Clamp(v, 0f, 1f) * 255);
        return new Rgb24(C(1.5f - MathF.Abs(4 * t - 3)), C(1.5f - MathF.Abs(4 * t - 2)), C(1.5f - MathF.Abs(4 * t - 1)));
    }
}

namespace WoundAI.Core;

public sealed record ImageQuality(double Sharpness, double Brightness, bool IsBlurry, bool IsTooDark, bool IsTooBright, bool IsTooSmall, IReadOnlyList<string> Tips)
{
    public bool IsAcceptable => !IsBlurry && !IsTooDark && !IsTooBright && !IsTooSmall;
}

/// <summary>Cheap heuristics on a grayscale thumbnail (long side ≈ 512 px): Laplacian variance, mean brightness.</summary>
public static class ImageQualityAnalyzer
{
    public const double BlurThreshold = 80;

    public static ImageQuality Analyze(byte[] gray, int w, int h, int originalWidth, int originalHeight)
    {
        if (gray.Length != w * h) throw new ArgumentException("gray length must equal w*h");

        double sum = 0; foreach (var b in gray) sum += b;
        double mean = gray.Length == 0 ? 0 : sum / gray.Length;

        double sharp = 0;
        if (w >= 3 && h >= 3)
        {
            double s = 0, s2 = 0; long n = 0;
            for (int y = 1; y < h - 1; y++)
                for (int x = 1; x < w - 1; x++)
                {
                    int i = y * w + x;
                    double lap = gray[i - w] + gray[i + w] + gray[i - 1] + gray[i + 1] - 4.0 * gray[i];
                    s += lap; s2 += lap * lap; n++;
                }
            double m = s / n;
            sharp = s2 / n - m * m;
        }

        bool blurry = sharp < BlurThreshold, dark = mean < 50, bright = mean > 215, small = Math.Min(originalWidth, originalHeight) < 224;
        var tips = new List<string>();
        if (blurry) tips.Add("The photo looks blurry. Hold steady and tap to focus on the wound.");
        if (dark) tips.Add("The photo is too dark. Move to better light.");
        if (bright) tips.Add("The photo is overexposed. Avoid direct flash or glare.");
        if (small) tips.Add("The photo resolution is low. Move closer or use a higher quality setting.");
        return new ImageQuality(Math.Round(sharp, 1), Math.Round(mean, 1), blurry, dark, bright, small, tips);
    }
}

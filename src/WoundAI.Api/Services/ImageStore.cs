using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace WoundAI.Api.Services;

public sealed class ImageStore
{
    public sealed record Prepared(byte[] Jpeg, int Width, int Height);

    private readonly string _root;

    public ImageStore(IConfiguration cfg, IHostEnvironment env)
    {
        var p = cfg["Storage:Path"] ?? "storage";
        _root = Path.GetFullPath(Path.IsPathRooted(p) ? p : Path.Combine(env.ContentRootPath, p));
        Directory.CreateDirectory(_root);
    }

    // Only JPEG and PNG are decoded from uploads. This shrinks the attack surface (see ImageSharp advisories, Oct 2026).
    private static readonly DecoderOptions SafeOptions = new()
    {
        Configuration = new Configuration(new JpegConfigurationModule(), new PngConfigurationModule()),
        MaxFrames = 1,
    };

    /// <summary>Decode (JPEG/PNG only), fix orientation, cap size, strip ALL metadata (GPS, device info), re-encode as JPEG.</summary>
    public Prepared Prepare(byte[] raw)
    {
        try
        {
            var info = Image.Identify(SafeOptions, raw);
            if (info is null) throw new ArgumentException("Please upload a JPEG or PNG photo.");
            if ((long)info.Width * info.Height > 40_000_000) throw new ArgumentException("That photo is too large.");

            using var img = Image.Load<Rgb24>(SafeOptions, raw);
            img.Mutate(x => x.AutoOrient());
            if (Math.Max(img.Width, img.Height) > 1600)
                img.Mutate(x => x.Resize(new ResizeOptions { Size = new Size(1600, 1600), Mode = ResizeMode.Max }));
            img.Metadata.ExifProfile = null;
            img.Metadata.IccProfile = null;
            img.Metadata.IptcProfile = null;
            img.Metadata.XmpProfile = null;
            using var ms = new MemoryStream();
            img.SaveAsJpeg(ms, new JpegEncoder { Quality = 90 });
            return new Prepared(ms.ToArray(), img.Width, img.Height);
        }
        catch (ArgumentException) { throw; }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new ArgumentException("That file isn't a valid image.", ex);
        }
    }

    public string Save(Guid userId, byte[] bytes)
    {
        var rel = Path.Combine(userId.ToString("N"), Guid.NewGuid().ToString("N") + ".jpg");
        var full = FullPath(rel);
        Directory.CreateDirectory(Path.GetDirectoryName(full)!);
        File.WriteAllBytes(full, bytes);
        return rel;
    }

    public void SaveSibling(string rel, string suffix, byte[] bytes) => File.WriteAllBytes(FullPath(rel + suffix), bytes);

    public string FullPath(string rel)
    {
        var full = Path.GetFullPath(Path.Combine(_root, rel));
        if (!full.StartsWith(_root, StringComparison.Ordinal)) throw new InvalidOperationException("Bad path");
        return full;
    }

    public void Delete(string rel)
    {
        foreach (var suffix in new[] { "", ".cam.png" })
        {
            var p = FullPath(rel + suffix);
            if (File.Exists(p)) File.Delete(p);
        }
    }

    public void DeleteUser(Guid userId)
    {
        var dir = FullPath(userId.ToString("N"));
        if (Directory.Exists(dir)) Directory.Delete(dir, recursive: true);
    }
}

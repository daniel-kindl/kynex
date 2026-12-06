using System.IO;
using System.Linq;
using System.Xml.Linq;
using Kynex.App.Tests.Support;
using SkiaSharp;

namespace Kynex.App.Tests.Brand;

/// <summary>Finds the brand asset files and the colors that the Android host defines.</summary>
internal static class BrandFiles
{
    public static string Host => Path.Combine(RepositoryFiles.Root, "src", "Kynex.Android");

    public static string Resources => Path.Combine(Host, "Resources");

    public static string Logo => Path.Combine(RepositoryFiles.Root, "assets", "brand", "kynex-logo.svg");

    public static string Drawable(string name)
    {
        return Path.Combine(Resources, "drawable", name + ".xml");
    }

    public static string AdaptiveIcon(string name)
    {
        return Path.Combine(Resources, "mipmap-anydpi", name + ".xml");
    }

    public static SKColor ResolveColor(string value)
    {
        const string PREFIX = "@color/";
        if (!value.StartsWith(PREFIX, System.StringComparison.Ordinal))
        {
            return SKColor.Parse(value);
        }

        string name = value[PREFIX.Length..];
        XElement entry = XDocument.Load(Path.Combine(Resources, "values", "colors.xml")).Descendants("color")
            .Single(element => string.Equals((string?)element.Attribute("name"), name, System.StringComparison.Ordinal));
        return SKColor.Parse(entry.Value.Trim());
    }

    public static string Hex(SKColor color)
    {
        return $"#{color.Red:X2}{color.Green:X2}{color.Blue:X2}";
    }

    public static string CaptureFolder()
    {
        string directory = Path.Combine(System.AppContext.BaseDirectory, "captures", "brand");
        _ = Directory.CreateDirectory(directory);
        return directory;
    }

    public static void Save(SKBitmap bitmap, string name)
    {
        using SKImage image = SKImage.FromBitmap(bitmap);
        using SKData data = image.Encode(SKEncodedImageFormat.Png, 100);
        File.WriteAllBytes(Path.Combine(CaptureFolder(), name + ".png"), data.ToArray());
    }

    public static SKBitmap Enlarge(SKBitmap bitmap, int factor)
    {
        SKBitmap result = new(bitmap.Width * factor, bitmap.Height * factor, SKColorType.Rgba8888, SKAlphaType.Premul);
        using SKCanvas canvas = new(result);
        using SKPaint paint = new() { IsAntialias = false };
        canvas.DrawBitmap(bitmap, new SKRect(0, 0, result.Width, result.Height), paint);
        return result;
    }
}

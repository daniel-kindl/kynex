using System;
using System.IO;
using System.Linq;
using System.Xml.Linq;
using Avalonia.Media;
using Kynex.App.Tests.Support;
using SkiaSharp;
using Xunit;

namespace Kynex.App.Tests.Brand;

/// <summary>AC-065: the adaptive launcher icon has a background, a foreground and a monochrome layer, and it stays legible at small sizes.</summary>
public sealed class LauncherIconTests
{
    private const float SAFE_ZONE_RADIUS = 33;
    private const float CENTER = 54;
    private static readonly XNamespace Android = "http://schemas.android.com/apk/res/android";

    [Theory]
    [InlineData("ic_launcher")]
    [InlineData("ic_launcher_round")]
    public void TheAdaptiveIconNamesABackgroundAForegroundAndAMonochromeLayer(string name)
    {
        XElement root = XDocument.Load(BrandFiles.AdaptiveIcon(name)).Root!;

        Assert.Equal("adaptive-icon", root.Name.LocalName);
        Assert.Equal("@drawable/ic_launcher_background", (string?)root.Element("background")?.Attribute(Android + "drawable"));
        Assert.Equal("@drawable/ic_launcher_foreground", (string?)root.Element("foreground")?.Attribute(Android + "drawable"));
        Assert.Equal("@drawable/ic_launcher_monochrome", (string?)root.Element("monochrome")?.Attribute(Android + "drawable"));
    }

    [Fact]
    public void EachLayerIsAVectorFileOnTheAdaptiveGrid()
    {
        foreach (string name in new[] { "ic_launcher_background", "ic_launcher_foreground", "ic_launcher_monochrome" })
        {
            Assert.True(File.Exists(BrandFiles.Drawable(name)), name);
            Assert.Equal(108, VectorArt.LoadAndroid(BrandFiles.Drawable(name)).Viewport);
        }
    }

    [Fact]
    public void TheManifestSetsTheIconAndTheRoundIcon()
    {
        string manifest = File.ReadAllText(Path.Combine(BrandFiles.Host, "AndroidManifest.xml"));

        Assert.Contains("android:icon=\"@mipmap/ic_launcher\"", manifest, StringComparison.Ordinal);
        Assert.Contains("android:roundIcon=\"@mipmap/ic_launcher_round\"", manifest, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ic_launcher_foreground")]
    [InlineData("ic_launcher_monochrome")]
    public void ALayerStaysInsideTheSafeZoneOfTheMask(string name)
    {
        VectorArt layer = VectorArt.LoadAndroid(BrandFiles.Drawable(name));

        Assert.All(layer.Points, point => Assert.InRange(double.Hypot(point.X - CENTER, point.Y - CENTER), 0, SAFE_ZONE_RADIUS));
    }

    [Fact]
    public void TheMonochromeLayerUsesOneColorAndTheShapesOfTheForeground()
    {
        VectorArt foreground = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_launcher_foreground"));
        VectorArt monochrome = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_launcher_monochrome"));

        _ = Assert.Single(monochrome.Shapes.Select(shape => shape.Color).Distinct());
        Assert.Equal(255, monochrome.Shapes[0].Color.Alpha);
        Assert.True(foreground.Shapes.Select(shape => shape.Data).SequenceEqual(monochrome.Shapes.Select(shape => shape.Data), StringComparer.Ordinal));
    }

    [Fact]
    public void TheBackgroundIsOneOpaqueCanvasColorThatFillsTheGrid()
    {
        VectorArt background = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_launcher_background"));

        VectorShape shape = Assert.Single(background.Shapes);
        Assert.Equal(new SKColor(0x0B, 0x0D, 0x11), shape.Color);
        SKPoint[] corners = [.. shape.Points.Distinct()];
        Assert.Equal(4, corners.Length);
        Assert.Equal(0, corners.Min(point => point.X));
        Assert.Equal(0, corners.Min(point => point.Y));
        Assert.Equal(108, corners.Max(point => point.X));
        Assert.Equal(108, corners.Max(point => point.Y));
    }

    [Fact]
    public void TheForegroundUsesTheNeutralStemAndTheBlueAccentOfTheTokens()
    {
        VectorArt foreground = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_launcher_foreground"));

        Assert.Equal("#F2F5F8", BrandFiles.Hex(foreground.Shapes[^1].Color));
        Assert.All(foreground.Shapes.SkipLast(1), shape => Assert.Equal("#6FA8FF", BrandFiles.Hex(shape.Color)));
    }

    [Fact]
    public void TheForegroundColorsHaveAtLeast3To1ContrastOnTheBackground()
    {
        VectorArt foreground = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_launcher_foreground"));
        SKColor canvas = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_launcher_background")).Shapes[0].Color;

        Assert.All(foreground.Shapes.Select(shape => shape.Color).Distinct(), color =>
            Assert.True(Contrast.Ratio(ToAvalonia(color), ToAvalonia(canvas)) >= 3, BrandFiles.Hex(color)));
    }

    [Theory]
    [InlineData(48)]
    [InlineData(96)]
    [InlineData(432)]
    public void TheLetterKStaysReadableUnderACircularMaskAtSmallSizes(int size)
    {
        SKColor canvas = BrandFiles.ResolveColor("@color/kynex_canvas");
        VectorArt foreground = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_launcher_foreground"));
        using SKBitmap render = foreground.Render(size, background: canvas, circleMask: true);

        Assert.Equal("#F2F5F8", BrandFiles.Hex(Sample(render, 38, 54)));
        Assert.Equal("#6FA8FF", BrandFiles.Hex(Sample(render, 66, 34)));
        Assert.Equal("#6FA8FF", BrandFiles.Hex(Sample(render, 66, 74)));
        Assert.Equal(BrandFiles.Hex(canvas), BrandFiles.Hex(Sample(render, 50, 36)));
        Assert.Equal(BrandFiles.Hex(canvas), BrandFiles.Hex(Sample(render, 72, 54)));
        Assert.Equal(BrandFiles.Hex(canvas), BrandFiles.Hex(Sample(render, 50, 72)));
        BrandFiles.Save(render, "launcher-" + size.ToString(System.Globalization.CultureInfo.InvariantCulture));
        if (size == 48)
        {
            using SKBitmap enlarged = BrandFiles.Enlarge(render, 8);
            BrandFiles.Save(enlarged, "launcher-48-x8");
        }
    }

    [Fact]
    public void TheMonochromeLayerKeepsTheGapsOfTheLetterAtSmallSizes()
    {
        VectorArt monochrome = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_launcher_monochrome"));
        using SKBitmap render = monochrome.Render(48, circleMask: true);

        Assert.True(Sample(render, 38, 54).Alpha > 250);
        Assert.True(Sample(render, 66, 34).Alpha > 250);
        Assert.True(Sample(render, 66, 74).Alpha > 250);
        Assert.Equal(0, Sample(render, 50, 36).Alpha);
        Assert.Equal(0, Sample(render, 72, 54).Alpha);
        Assert.Equal(0, Sample(render, 50, 72).Alpha);

        // The ink is white and transparent elsewhere. The saved render uses the dark tile, so that a reviewer sees the ink.
        using SKBitmap onTile = monochrome.Render(48, background: BrandFiles.ResolveColor("@color/kynex_canvas"), circleMask: true);
        using SKBitmap enlarged = BrandFiles.Enlarge(onTile, 8);
        BrandFiles.Save(enlarged, "launcher-monochrome-48-x8");
    }

    [Fact]
    public void TheLetterIsSymmetricAboveAndBelowItsAxisWithNoTeethAtTheStem()
    {
        VectorArt layer = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_launcher_monochrome"));
        using SKBitmap render = layer.Render(216);

        for (int y = 0; y < 108; y++)
        {
            for (int x = 0; x < 216; x++)
            {
                Assert.InRange(Math.Abs(render.GetPixel(x, y).Alpha - render.GetPixel(x, 215 - y).Alpha), 0, 40);
            }
        }
    }

    [Theory]
    [InlineData("ic_launcher_foreground")]
    [InlineData("ic_launcher_monochrome")]
    public void TheArmsStartInsideTheStemAndTheStemIsDrawnLast(string name)
    {
        VectorArt layer = VectorArt.LoadAndroid(BrandFiles.Drawable(name));
        SKPoint[] stem = [.. layer.Shapes[^1].Points];
        float left = stem.Min(point => point.X);
        float right = stem.Max(point => point.X);

        foreach (VectorShape arm in layer.Shapes.SkipLast(1))
        {
            float start = arm.Points.Min(point => point.X);
            Assert.True(start >= left && start < right, "An arm starts outside the stem.");
        }
    }

    [Fact]
    public void TheColumnJustRightOfTheStemHasOneRunOfInk()
    {
        VectorArt layer = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_launcher_monochrome"));
        float right = layer.Shapes[^1].Points.Max(point => point.X);
        using SKBitmap render = layer.Render(432);
        int column = (int)((right + 1) * 4);

        int runs = 0;
        bool inInk = false;
        for (int y = 0; y < 432; y++)
        {
            bool ink = render.GetPixel(column, y).Alpha > 128;
            runs += ink && !inInk ? 1 : 0;
            inInk = ink;
        }

        Assert.Equal(1, runs);
    }

    private static SKColor Sample(SKBitmap render, float x, float y)
    {
        float scale = render.Width / 108f;
        return render.GetPixel((int)(x * scale), (int)(y * scale));
    }

    private static Color ToAvalonia(SKColor color)
    {
        return Color.FromRgb(color.Red, color.Green, color.Blue);
    }
}

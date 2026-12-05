using System.IO;
using System.Linq;
using SkiaSharp;
using Xunit;

namespace Kynex.App.Tests.Brand;

/// <summary>AC-065: the logo is a source-controlled vector asset, and the launcher foreground uses its geometry.</summary>
public sealed class LogoTests
{
    [Fact]
    public void TheLogoIsAVectorFileUnderSourceControl()
    {
        Assert.True(File.Exists(BrandFiles.Logo));
        Assert.EndsWith(".svg", BrandFiles.Logo, System.StringComparison.Ordinal);
    }

    [Fact]
    public void TheLogoHasAStemAndTwoArmsInTheTwoBrandColors()
    {
        VectorArt logo = VectorArt.LoadSvg(BrandFiles.Logo);

        Assert.Equal(3, logo.Shapes.Count);
        Assert.Equal(
            [BrandFiles.ResolveColor("@color/kynex_text_primary"), BrandFiles.ResolveColor("@color/kynex_action"), BrandFiles.ResolveColor("@color/kynex_action")],
            logo.Shapes.Select(shape => shape.Color));
    }

    [Fact]
    public void TheLogoAndTheLauncherForegroundShareOneGeometry()
    {
        VectorArt logo = VectorArt.LoadSvg(BrandFiles.Logo);
        VectorArt foreground = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_launcher_foreground"));

        Assert.Equal(foreground.Viewport, logo.Viewport);
        Assert.True(foreground.Shapes.Select(shape => shape.Data).SequenceEqual(logo.Shapes.Select(shape => shape.Data), System.StringComparer.Ordinal));
    }

    [Fact]
    public void TheLogoKeepsEachShapeInsideItsViewport()
    {
        VectorArt logo = VectorArt.LoadSvg(BrandFiles.Logo);

        Assert.All(logo.Points, point =>
        {
            Assert.InRange(point.X, 0, logo.Viewport);
            Assert.InRange(point.Y, 0, logo.Viewport);
        });
    }

    [Fact]
    public void TheLogoRendersWithATransparentBackground()
    {
        VectorArt logo = VectorArt.LoadSvg(BrandFiles.Logo);
        using SKBitmap render = logo.Render(512);

        Assert.Equal(0, render.GetPixel(2, 2).Alpha);
        BrandFiles.Save(render, "logo-512");
    }
}

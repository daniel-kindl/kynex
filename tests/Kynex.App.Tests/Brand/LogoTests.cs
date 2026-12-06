using System.IO;
using System.Linq;
using System.Xml.Linq;
using SkiaSharp;
using Xunit;

namespace Kynex.App.Tests.Brand;

/// <summary>AC-065: the logo is a source-controlled vector asset, and the launcher foreground uses its geometry.</summary>
public sealed class LogoTests
{
    [Fact]
    public void TheLogoIsAnSvgFileUnderSourceControl()
    {
        Assert.True(File.Exists(BrandFiles.Logo));
        Assert.Equal("svg", XDocument.Load(BrandFiles.Logo).Root?.Name.LocalName);
    }

    [Fact]
    public void TheLogoHasACanvasTileTwoBlueArmsAndANeutralStem()
    {
        VectorArt logo = VectorArt.LoadSvg(BrandFiles.Logo);

        Assert.Equal(
            [BrandFiles.ResolveColor("@color/kynex_canvas"), BrandFiles.ResolveColor("@color/kynex_action"), BrandFiles.ResolveColor("@color/kynex_action"), BrandFiles.ResolveColor("@color/kynex_text_primary")],
            logo.Shapes.Select(shape => shape.Color));
    }

    [Fact]
    public void TheLogoIsTheLauncherBackgroundAndTheLauncherForeground()
    {
        VectorArt logo = VectorArt.LoadSvg(BrandFiles.Logo);
        VectorArt background = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_launcher_background"));
        VectorArt foreground = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_launcher_foreground"));

        Assert.Equal(foreground.Viewport, logo.Viewport);
        string[] layers = [.. background.Shapes.Concat(foreground.Shapes).Select(shape => shape.Data)];
        Assert.True(layers.SequenceEqual(logo.Shapes.Select(shape => shape.Data), System.StringComparer.Ordinal));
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
    public void TheLogoHasItsOwnDarkTileSoThatItReadsOnALightPage()
    {
        VectorArt logo = VectorArt.LoadSvg(BrandFiles.Logo);
        using SKBitmap render = logo.Render(512);

        Assert.Equal("#0B0D11", BrandFiles.Hex(render.GetPixel(2, 2)));
        Assert.Equal(255, render.GetPixel(2, 2).Alpha);
        Assert.Equal("#F2F5F8", BrandFiles.Hex(render.GetPixel(170, 256)));
        BrandFiles.Save(render, "logo-512");
    }
}

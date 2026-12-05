using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using SkiaSharp;
using Xunit;

namespace Kynex.App.Tests.Brand;

/// <summary>AC-065: the notification small icon is one color, because Android reads only its alpha, and it stays legible at 24 px.</summary>
public sealed class NotificationIconTests
{
    private const int SMALL_ICON_SIZE = 24;

    [Fact]
    public void TheNotificationIconIsAVectorFileOn24Units()
    {
        Assert.True(File.Exists(BrandFiles.Drawable("ic_stat_kynex")));
        Assert.Equal(24, VectorArt.LoadAndroid(BrandFiles.Drawable("ic_stat_kynex")).Viewport);
    }

    [Fact]
    public void TheNotificationIconUsesOneOpaqueColor()
    {
        VectorArt icon = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_stat_kynex"));

        SKColor color = Assert.Single(icon.Shapes.Select(shape => shape.Color).Distinct());
        Assert.Equal(255, color.Alpha);
    }

    [Fact]
    public void TheNotificationIconKeepsOneUnitOfPaddingInsideTheGrid()
    {
        VectorArt icon = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_stat_kynex"));

        Assert.All(icon.Points, point =>
        {
            Assert.InRange(point.X, 1, 23);
            Assert.InRange(point.Y, 1, 23);
        });
    }

    [Fact]
    public void TheNotificationIconIsNotTheShapeOfTheLauncherForeground()
    {
        VectorArt icon = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_stat_kynex"));
        VectorArt foreground = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_launcher_foreground"));

        Assert.False(foreground.Shapes.Select(shape => shape.Data).SequenceEqual(icon.Shapes.Select(shape => shape.Data), StringComparer.Ordinal));
    }

    [Fact]
    public void TheLetterKStaysReadableAt24Pixels()
    {
        VectorArt icon = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_stat_kynex"));
        using SKBitmap render = icon.Render(SMALL_ICON_SIZE);

        // Ink: the stem and the end of each arm. Gaps: above and below the junction and right of it.
        (int X, int Y)[] ink = [(7, 12), (17, 5), (17, 19)];
        (int X, int Y)[] gaps = [(12, 5), (12, 19), (19, 12)];
        Assert.All(ink, point => Assert.True(render.GetPixel(point.X, point.Y).Alpha > 230, $"ink at {point}"));
        Assert.All(gaps, point => Assert.True(render.GetPixel(point.X, point.Y).Alpha < 25, $"gap at {point}"));
        using SKBitmap onStatusBar = icon.Render(SMALL_ICON_SIZE, background: BrandFiles.ResolveColor("@color/kynex_canvas"));
        BrandFiles.Save(onStatusBar, "notification-24");
        using SKBitmap enlarged = BrandFiles.Enlarge(onStatusBar, 16);
        BrandFiles.Save(enlarged, "notification-24-x16");
    }

    [Fact]
    public void TheStemEdgesFallOnWholePixelsAt24Pixels()
    {
        VectorArt icon = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_stat_kynex"));
        using SKBitmap render = icon.Render(SMALL_ICON_SIZE);

        Assert.Equal(0, render.GetPixel(4, 12).Alpha);
        Assert.Equal(255, render.GetPixel(5, 5).Alpha);
        Assert.Equal(255, render.GetPixel(8, 5).Alpha);
        Assert.Equal(0, render.GetPixel(9, 5).Alpha);
    }

    [Fact]
    public void TheLetterIsSymmetricAboveAndBelowItsAxis()
    {
        VectorArt icon = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_stat_kynex"));
        using SKBitmap render = icon.Render(SMALL_ICON_SIZE);

        for (int y = 0; y < SMALL_ICON_SIZE / 2; y++)
        {
            for (int x = 0; x < SMALL_ICON_SIZE; x++)
            {
                Assert.InRange(Math.Abs(render.GetPixel(x, y).Alpha - render.GetPixel(x, SMALL_ICON_SIZE - 1 - y).Alpha), 0, 40);
            }
        }
    }

    [Fact]
    public void TheLetterKHasTheSameReadingAt48Pixels()
    {
        VectorArt icon = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_stat_kynex"));
        using SKBitmap render = icon.Render(48);

        Assert.True(render.GetPixel(14, 24).Alpha > 230);
        Assert.True(render.GetPixel(34, 10).Alpha > 230);
        Assert.True(render.GetPixel(34, 38).Alpha > 230);
        Assert.True(render.GetPixel(24, 10).Alpha < 25);
        Assert.True(render.GetPixel(38, 24).Alpha < 25);
        using SKBitmap onStatusBar = icon.Render(48, background: BrandFiles.ResolveColor("@color/kynex_canvas"));
        BrandFiles.Save(onStatusBar, "notification-48");
    }

    [Fact]
    public void TheInkCoversBetweenAFifthAndAHalfOfTheIconAt24Pixels()
    {
        VectorArt icon = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_stat_kynex"));
        using SKBitmap render = icon.Render(SMALL_ICON_SIZE);

        double coverage = Enumerable.Range(0, SMALL_ICON_SIZE)
            .SelectMany(y => Enumerable.Range(0, SMALL_ICON_SIZE).Select(x => render.GetPixel(x, y).Alpha / 255.0))
            .Average();
        Assert.InRange(coverage, 0.2, 0.5);
    }

    [Fact]
    public void TheStemIsAtLeastThreePixelsWideAt24Pixels()
    {
        VectorArt icon = VectorArt.LoadAndroid(BrandFiles.Drawable("ic_stat_kynex"));
        using SKBitmap render = icon.Render(SMALL_ICON_SIZE);

        List<int> solid = [.. Enumerable.Range(0, SMALL_ICON_SIZE).Where(x => render.GetPixel(x, 12).Alpha > 230)];
        Assert.True(solid.Count >= 3, "The solid run of the stem row is too narrow.");
    }

    [Fact]
    public void TheRecordingNotificationsUseTheBrandIconInPlaceOfASystemIcon()
    {
        string[] files =
        [
            Path.Combine(BrandFiles.Host, "Platform", "RecordingNotificationBuilder.cs"),
            Path.Combine(BrandFiles.Host, "Smoke", "SmokeService.cs"),
        ];

        Assert.All(files, file =>
        {
            string code = File.ReadAllText(file);
            Assert.Contains("SetSmallIcon(Resource.Drawable.ic_stat_kynex)", code, StringComparison.Ordinal);
            Assert.DoesNotContain("Drawable.StatSys", code, StringComparison.Ordinal);
        });
    }
}

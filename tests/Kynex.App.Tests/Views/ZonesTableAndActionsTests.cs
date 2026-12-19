using System;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// The heart rate zones are one table: a row for each zone with its start field and its range in bpm. An action that
/// does work, such as Search again or Use the default limits, looks like a button; only a dismiss is quiet text.
/// </summary>
public sealed class ZonesTableAndActionsTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.WIDE, 1)]
    [InlineData(360, 1)]
    [InlineData(UiTree.NARROW, 2)]
    public Task EachZoneIsOneRowWithItsStartAndItsRange(double width, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, 1600, textScale).ConfigureAwait(true);
            await navigator.ShowZonesAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            HeartRateZonesViewModel zones = Assert.IsType<HeartRateZonesViewModel>(navigator.Current);
            zones.MaximumText = "190";
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("SaveZones"))).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            for (int zone = 1; zone <= 5; zone++)
            {
                string number = zone.ToString(CultureInfo.InvariantCulture);
                Rect name = Box(UiTree.Find<TextBlock>(window, "Zone " + number), window);
                Rect field = Box(UiTree.Find<TextBox>(window, "Zone " + number + " starts at (%)"), window);
                Assert.True(name.Center.Y >= field.Top && name.Center.Y <= field.Bottom, "Zone " + number + " and its field are not on one row.");
            }

            Rect top = Box(UiTree.Find<TextBlock>(window, "Zone 5"), window);
            Rect range = Box(UiTree.Find<TextBlock>(window, "171 to 190 bpm"), window);
            Assert.True(textScale > 1 || (range.Center.Y >= top.Top - 16 && range.Center.Y <= top.Bottom + 16), "The range of zone 5 is not on its row.");
            Assert.False(UiTree.Has<TextBox>(window, "Zone 5 ends at (%)"), "The end of zone 5 still has a field.");
            Assert.False(UiTree.Has<TextBlock>(window, "Your zones"), "The zones still show twice.");
            AssertLooksLikeAButton(UiTree.Find<Button>(window, UiTree.Text("UseDefaultZones")));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Zones-table-{width:F0}-{textScale * 100:F0}"));
        });
    }

    [Fact]
    public Task SearchAgainLooksLikeAButton()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.WIDE).ConfigureAwait(true);
            await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("OpenSensors"))).ConfigureAwait(true);
            SensorsViewModel sensors = Assert.IsType<SensorsViewModel>(navigator.Current);
            await sensors.SearchCompletion.ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            AssertLooksLikeAButton(UiTree.Find<Button>(window, UiTree.Text("SensorsSearch")));
        });
    }

    private static void AssertLooksLikeAButton(Button button)
    {
        Assert.False(button.Classes.Contains("quiet"), "The action is quiet text.");
        Assert.True(button.BorderThickness.Left >= 1, "The action has no outline.");
    }

    private static Rect Box(Control control, Visual root)
    {
        return new Rect(control.Bounds.Size).TransformToAABB(control.TransformToVisual(root)!.Value);
    }
}

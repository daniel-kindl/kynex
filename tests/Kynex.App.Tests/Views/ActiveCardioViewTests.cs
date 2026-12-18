using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.App.Views;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// The cardio layout of the active workout in a headless window: the header with the time and the heart rate, the heart rate,
/// the time, the large zone bar and the trend in that order, the collapsed values, and the primary action after Stop.
/// </summary>
public sealed class ActiveCardioViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task RunningCardioShowsTheHeaderTheHeroTheTimeTheLargeZoneBarAndTheTrendInOrder(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await CardioScreen.StartRunningAsync(_workspace, width, height, textScale).ConfigureAwait(true);

            TextBlock header = UiTree.Find<TextBlock>(window, UiTree.Text("ElapsedLabel") + " " + active.ElapsedText);
            ScrollViewer content = UiTree.All<ScrollViewer>(window).First();
            Assert.True(Top(header, window) < Top(content, window), "The time is not in the header.");
            ZoneBar bar = Assert.Single(UiTree.All<ZoneBar>(window));
            Assert.True(bar.IsLarge);
            Assert.Equal(active.Live.ZoneBarName, Avalonia.Automation.AutomationProperties.GetName(bar));
            TextBlock hero = UiTree.All<TextBlock>(window).First(block => string.Equals(block.Text, active.HeartRate.ValueText, StringComparison.Ordinal) && block.Classes.Contains("metric"));
            TextBlock elapsed = UiTree.Find<TextBlock>(window, UiTree.Text("CardioElapsedLabel"));
            HeartRateChart trend = Assert.Single(UiTree.All<HeartRateChart>(window));
            Assert.True(Top(hero, window) < Top(elapsed, window), "The heart rate is not above the time.");
            Assert.True(Top(elapsed, window) < Top(bar, window), "The time is not above the zone bar.");
            Assert.True(Top(bar, window) + bar.Bounds.Height <= Top(trend, window), "The trend is not under the zone bar.");
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("SaveCardio")));
            _ = UiTree.Find<Button>(window, UiTree.Text("StopCardio"));
            _ = UiTree.Find<Button>(window, UiTree.Text("Pause"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Active-cardio-running-" + Size(width, height, textScale));
        });
    }

    [Fact]
    public Task TheCollapsedRowOpensAndClosesTheValuesAndAScreenReaderHearsTheState()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, ActiveWorkoutViewModel active) = await CardioScreen.StartRunningAsync(_workspace, UiTree.NARROW, 640, 1).ConfigureAwait(true);
            const string COLLAPSED_NAME = "Distance and resistance, collapsed";
            Assert.Equal(COLLAPSED_NAME, active.Cardio.ValuesToggleName);
            ToggleButton row = UiTree.Find<ToggleButton>(window, COLLAPSED_NAME);
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("SaveCardio")));
            Assert.True(row.Bounds.Height >= 48);

            await CardioScreen.ToggleAsync(row).ConfigureAwait(true);

            Assert.True(active.Cardio.IsValuesExpanded);
            _ = UiTree.Find<Button>(window, UiTree.Text("SaveCardio"));
            ToggleButton open = UiTree.Find<ToggleButton>(window, "Distance and resistance, expanded");
            Assert.Equal("Distance and resistance, expanded", Avalonia.Automation.AutomationProperties.GetName(open));
            Assert.True(open.IsChecked);
            Assert.Empty(TargetAudit.Run(window));

            await CardioScreen.ToggleAsync(open).ConfigureAwait(true);

            Assert.False(UiTree.Has<Button>(window, UiTree.Text("SaveCardio")));
            Assert.Equal("Distance and resistance, collapsed", Avalonia.Automation.AutomationProperties.GetName(UiTree.Find<ToggleButton>(window, "Distance and resistance, collapsed")));
        });
    }

    private static double Top(Control control, Visual root)
    {
        return control.TranslatePoint(default, root)!.Value.Y;
    }

    private static string Size(double width, double height, double textScale)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{width:F0}x{height:F0}-{textScale * 100:F0}");
    }
}

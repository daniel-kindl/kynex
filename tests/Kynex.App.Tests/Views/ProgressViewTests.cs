using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Automation.Peers;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.VisualTree;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.App.Views;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-025 and AC-064 in a headless window: Progress has headings, named choices, charts with a unit, a cue for a missing
/// value and a text summary. It meets the target rules and fits at the narrowest width, in landscape and with the
/// largest font.
/// </summary>
public sealed class ProgressViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 914, 1)]
    [InlineData(914, UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    public Task ProgressMeetsTheTargetAndTextRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            await ProgressWorkouts.RecordAsync(_workspace).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            string size = string.Create(CultureInfo.InvariantCulture, $"{width:F0}x{height:F0}-{textScale * 100:F0}");

            _ = Assert.Single(UiTree.All<TextBlock>(window), static block => string.Equals(block.Text, UiTree.Text("ProgressTitle"), StringComparison.Ordinal) && AutomationProperties.GetHeadingLevel(block) == 1);
            Assert.Equal(2, AutomationProperties.GetHeadingLevel(ProgressPage.Find<TextBlock>(window, UiTree.Text("StrengthTitle"))));
            Assert.Equal(2, AutomationProperties.GetHeadingLevel(ProgressPage.Find<TextBlock>(window, UiTree.Text("CardioTitle"))));
            _ = ProgressPage.Find<TextBlock>(window, UiTree.Text("ChartVolumeKilograms"));
            _ = ProgressPage.Find<RadioButton>(window, "Back squat");
            _ = ProgressPage.Find<RadioButton>(window, UiTree.Text("PeriodTwelveWeeks"));
            Assert.True(ProgressPage.Any<Control>(window, static control => (AutomationProperties.GetName(control) ?? string.Empty).StartsWith(UiTree.Text("ChartVolumeKilograms") + ". Workouts: 2.", StringComparison.Ordinal)));
            Assert.Empty(ProgressPage.Audit(window, TargetAudit.Run));
            Assert.Empty(ProgressPage.Audit(window, TargetAudit.ClippedText));
            UiTree.Capture(window, "Progress-" + size);

            ProgressViewModel progress = Assert.IsType<ProgressViewModel>(navigator.Current);
            await progress.CardioSeries[1].SelectCommand.ExecuteAsync().ConfigureAwait(true);
            progress.StrengthChart.ShowsTable = true;
            await UiTree.WaitAsync().ConfigureAwait(true);

            _ = ProgressPage.Find<TextBlock>(window, UiTree.Text("ChartDistanceKilometres"));
            Assert.True(ProgressPage.Any<ChartBarView>(window, static bar => bar.IsEffectivelyVisible && bar.IsMissing && string.Equals(bar.ValueText, UiTree.Text("ChartNoValue"), StringComparison.Ordinal)));
            Assert.Empty(ProgressPage.Audit(window, TargetAudit.Run));
            Assert.Empty(ProgressPage.Audit(window, TargetAudit.ClippedText));
            UiTree.Capture(window, "Progress-cardio-table-" + size);
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task AnEmptyPeriodShowsTheEmptyStateAndTheZoneSettings(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, textScale: textScale).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("ProgressEmpty"));
            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("StrengthTitle")));
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("EditZones"))).ConfigureAwait(true);
            _ = Assert.IsType<HeartRateZonesViewModel>(navigator.Current);
            Assert.Empty(TargetAudit.Run(window));
        });
    }

    [Fact]
    public Task TheTableToggleHasANameAndReplacesTheBars()
    {
        return Ui.RunAsync(async () =>
        {
            await ProgressWorkouts.RecordAsync(_workspace).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            ToggleButton toggle = UiTree.All<ToggleButton>(window).First(static button => button.IsEffectivelyVisible && string.Equals(AutomationProperties.GetName(button), UiTree.Text("ShowTable"), StringComparison.Ordinal));

            toggle.IsChecked = true;
            UiTree.Settle();

            Assert.True(Assert.IsType<ProgressViewModel>(navigator.Current).StrengthChart.ShowsTable);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task EachBarIsOneNamedControlThatFitsItsTexts(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            await ProgressWorkouts.RecordAsync(_workspace).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 640, textScale).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            ProgressChart chart = Assert.IsType<ProgressViewModel>(navigator.Current).StrengthChart;

            ChartBarView[] bars = [.. UiTree.All<ChartBarView>(window).Where(bar => chart.Bars.Any(shown => string.Equals(shown.Name, AutomationProperties.GetName(bar), StringComparison.Ordinal)))];

            Assert.Equal(chart.Bars.Select(static bar => (bar.Label, bar.ValueText, bar.Height, bar.IsMissing)), bars.Select(static bar => (bar.Label ?? string.Empty, bar.ValueText ?? string.Empty, bar.BarHeight, bar.IsMissing)));
            Assert.All(bars, bar =>
            {
                // A screen reader reads each bar as one text element with its date and value.
                AutomationPeer peer = ControlAutomationPeer.CreatePeerForElement(bar);
                Assert.True(peer.IsContentElement());
                Assert.True(peer.IsControlElement());
                Assert.Equal(AutomationControlType.Text, peer.GetAutomationControlType());
                Assert.Equal(AutomationProperties.GetName(bar), peer.GetName());
                Assert.Empty(bar.GetVisualChildren());
                Assert.True(bar.Bounds.Width >= ChartBarView.MinimumWidth);
                Assert.True(bar.Bounds.Width >= bar.ValueWidth && bar.Bounds.Width >= bar.LabelWidth);
                Assert.True(bar.Bounds.Height > ProgressChart.PlotHeight + (2 * bar.TextHeight));
            });
        });
    }

    [Fact]
    public Task EachChoiceDrawsItsMarkWithOneControl()
    {
        return Ui.RunAsync(async () =>
        {
            await ProgressWorkouts.RecordAsync(_workspace).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            RadioButton[] choices = [.. UiTree.All<RadioButton>(window).Where(static choice => choice.IsEffectivelyVisible)];

            Assert.NotEmpty(choices);
            Assert.Contains(choices, static choice => choice.IsChecked == true);
            Assert.All(choices, static choice =>
            {
                Assert.Empty(choice.GetVisualDescendants().OfType<Ellipse>());
                RadioGlyph glyph = Assert.Single(choice.GetVisualDescendants().OfType<RadioGlyph>());
                Assert.Equal(choice.IsChecked, glyph.IsChecked);
            });
        });
    }
}

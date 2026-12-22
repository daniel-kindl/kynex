using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>R11 in a headless window: a button of History opens the sets per muscle, and Back returns the focus to it.</summary>
public sealed class MuscleSetsViewTests : IDisposable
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
    public Task ThePageMeetsTheTargetAndTextRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await ShowHistoryAsync(width, height, textScale).ConfigureAwait(true);
            string size = string.Create(CultureInfo.InvariantCulture, $"{width:F0}x{height:F0}-{textScale * 100:F0}");
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Muscles-from-history-" + size);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("MuscleSetsTitle"))).ConfigureAwait(true);

            _ = Assert.IsType<MuscleSetsViewModel>(navigator.Current);
            Assert.False(UiTree.Find<Button>(window, UiTree.Text("PreviousWeek")).IsEffectivelyEnabled);
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.LabelsNotInName(window));
            Assert.Empty(TargetAudit.ClippedText(window));

            // Each bar has room, and its length follows the sets: 12, 12 and 3 of 12.
            IReadOnlyList<ProgressBar> bars = [.. UiTree.All<ProgressBar>(window).Where(static bar => bar.IsEffectivelyVisible)];
            Assert.Equal([12d, 12d, 3d], bars.Select(static bar => bar.Value));
            Assert.All(bars, static bar => Assert.True(bar.Maximum is 12d && bar.Bounds.Width >= 40));
            UiTree.Capture(window, "Muscles-" + size);
        });
    }

    [Fact]
    public Task HistoryOpensWithTheFocusOnTheFirstWorkout()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await ShowHistoryAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);

            HistoryItem first = Assert.IsType<HistoryViewModel>(navigator.Current).Workouts()[0];
            Assert.Same(first, Assert.IsType<Button>(window.FocusManager?.GetFocusedElement()).DataContext);
        });
    }

    [Fact]
    public Task BackReturnsTheFocusToTheButton()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await ShowHistoryAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("MuscleSetsTitle"))).ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Back"))).ConfigureAwait(true);

            _ = Assert.IsType<HistoryViewModel>(navigator.Current);
            Assert.Equal(UiTree.Text("MuscleSetsTitle"), UiTree.NameOf(Assert.IsType<Button>(window.FocusManager?.GetFocusedElement())));
        });
    }

    private async Task<(Window Window, Navigator Navigator)> ShowHistoryAsync(double width, double height, double textScale)
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 12).ConfigureAwait(true);
        _ = await _workspace.FinishedBodyweightWorkoutAsync(sets: 3).ConfigureAwait(true);
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
        await navigator.ShowTabAsync(Tab.History).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        return (window, navigator);
    }
}

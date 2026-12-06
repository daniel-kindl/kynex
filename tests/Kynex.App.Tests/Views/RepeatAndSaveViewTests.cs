using System;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-006, AC-027, AC-060 and AC-063 in a headless window: Repeat and Save as routine on the summary, the detail and
/// Workouts meet the target rules and fit with the largest font. The name sheet takes the focus, shows its error, and
/// gives the focus back to Save as routine when it closes.
/// </summary>
public sealed class RepeatAndSaveViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 1400, 1)]
    [InlineData(UiTree.WIDE, 1400, 1)]
    [InlineData(UiTree.NARROW, 2400, 2)]
    public Task TheDetailWithRepeatAndSaveAsRoutineMeetsTheTargetAndTextRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await OpenDetailAsync(width, height, textScale).ConfigureAwait(true);

            _ = UiTree.Find<Button>(window, UiTree.Text("RepeatWorkout"));
            _ = UiTree.Find<Button>(window, UiTree.Text("SaveAsRoutine"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Detail-repeat-{width:F0}-{textScale * 100:F0}"));
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task TheNameSheetTakesTheFocusShowsItsErrorAndGivesTheFocusBack(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await OpenDetailAsync(UiTree.NARROW, 640, textScale).ConfigureAwait(true);
            WorkoutDetailViewModel detail = Assert.IsType<WorkoutDetailViewModel>(navigator.Current);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("SaveAsRoutine"))).ConfigureAwait(true);

            TextBox name = UiTree.Find<TextBox>(window, UiTree.Text("RoutineNameLabel"));
            Assert.Same(name, window.FocusManager?.GetFocusedElement());
            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("DurationLabel")));
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("SaveRoutine"))).ConfigureAwait(true);
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("RoutineNameRequired"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Routine-name-error-320-{textScale * 100:F0}"));

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("CloseSheet"))).ConfigureAwait(true);

            Assert.False(detail.NameSheet.IsOpen);
            Assert.Same(UiTree.Find<Button>(window, UiTree.Text("SaveAsRoutine")), window.FocusManager?.GetFocusedElement());

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("SaveAsRoutine"))).ConfigureAwait(true);
            detail.NameSheet.NameText = "Leg day";
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("SaveRoutine"))).ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, Fill("RoutineSaved", "Leg day"));
            Assert.Same(UiTree.Find<Button>(window, UiTree.Text("SaveAsRoutine")), window.FocusManager?.GetFocusedElement());
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Detail-saved-320-{textScale * 100:F0}"));
        });
    }

    [Fact]
    public Task BackClosesTheNameSheetAndKeepsTheDetail()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await OpenDetailAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("SaveAsRoutine"))).ConfigureAwait(true);

            Assert.True(await navigator.GoBackAsync().ConfigureAwait(true));
            await UiTree.WaitAsync().ConfigureAwait(true);

            _ = Assert.IsType<WorkoutDetailViewModel>(navigator.Current);
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("DurationLabel"));
            Assert.Same(UiTree.Find<Button>(window, UiTree.Text("SaveAsRoutine")), window.FocusManager?.GetFocusedElement());
        });
    }

    [Theory]
    [InlineData(UiTree.NARROW, 1)]
    [InlineData(UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 2)]
    public Task WorkoutsWithARepeatMeetsTheTargetAndTextRules(double width, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            _ = await _workspace.FinishedWorkoutAsync(sets: 2).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, 1200, textScale).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Workouts).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("RepeatTitle"));
            Button repeat = UiTree.Find<Button>(window, Fill("RepeatLastName", "12/5/2026"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.LabelsNotInName(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Workouts-repeat-{width:F0}-{textScale * 100:F0}"));

            await UiTree.ClickAsync(repeat).ConfigureAwait(true);

            _ = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        });
    }

    private static string Fill(string key, string value)
    {
        return UiTree.Text(key).Replace("{0}", value, StringComparison.Ordinal);
    }

    private async Task<(Window Window, Navigator Navigator)> OpenDetailAsync(double width, double height, double textScale)
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 2).ConfigureAwait(true);
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
        await navigator.ShowTabAsync(Tab.History).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        await UiTree.ClickAsync(Assert.Single(UiTree.All<Button>(window), static button => button.DataContext is HistoryItem)).ConfigureAwait(true);
        return (window, navigator);
    }
}

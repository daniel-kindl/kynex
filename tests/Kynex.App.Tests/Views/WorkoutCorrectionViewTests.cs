using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// R9 in a headless window: the correction of a finished workout meets the target rules, each
/// edit box has a visible label, the text fits with the largest font, and a remove question takes the focus.
/// </summary>
public sealed class WorkoutCorrectionViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 1800, 1)]
    [InlineData(UiTree.NARROW, 3200, 2)]
    public Task TheCorrectionMeetsTheTargetAndTextRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await OpenCorrectionAsync(width, height, textScale).ConfigureAwait(true);

            _ = Assert.IsType<WorkoutCorrectionViewModel>(navigator.Current);
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("TimeTitle"));
            _ = UiTree.Find<Button>(window, UiTree.Text("SaveTimes"));
            _ = UiTree.Find<Button>(window, UiTree.Text("SaveNotes"));
            _ = UiTree.Find<Button>(window, UiTree.Text("AddSet"));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("DetailSets") + " 2");
            Assert.True(UiTree.HasIcon(window, "IconSets"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Correction-{width:F0}-{textScale * 100:F0}"));
        });
    }

    [Fact]
    public Task ARemoveQuestionTakesTheFocusAndCancelReturnsToTheForm()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await OpenCorrectionAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            WorkoutCorrectionViewModel correction = Assert.IsType<WorkoutCorrectionViewModel>(navigator.Current);

            await UiTree.ClickAsync(UiTree.All<Button>(window).First(button => button.Command == correction.Activities[0].ToggleActionsCommand)).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.All<Button>(window).First(button => button.Command == correction.Activities[0].RemoveCommand)).ConfigureAwait(true);

            Assert.True(correction.HasConfirmation);
            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("TimeTitle")));
            Assert.Same(UiTree.Find<Button>(window, UiTree.Text("Cancel")), window.FocusManager?.GetFocusedElement());
            Assert.Empty(TargetAudit.Run(window));
            UiTree.Capture(window, "Correction-question-320");

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Cancel"))).ConfigureAwait(true);

            Assert.False(correction.HasConfirmation);
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("TimeTitle"));
            _ = Assert.Single(correction.Activities);
        });
    }

    [Fact]
    public Task TheCardioValuesAStatusAndThePickerMeetTheTargetRules()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await OpenCorrectionAsync(UiTree.NARROW, 1800, 1).ConfigureAwait(true);
            WorkoutCorrectionViewModel correction = Assert.IsType<WorkoutCorrectionViewModel>(navigator.Current);
            await correction.AddCardioAsync(CardioType.Running).ConfigureAwait(true);
            correction.Cardio.PeakHeartRateText = "400";
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("SaveCardio"))).ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("StatusInvalidCardioCorrection"));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("LabelPeakHeartRate"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "Correction-cardio-320");

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("AddExercise"))).ConfigureAwait(true);

            Assert.True(correction.IsPickerOpen);
            Assert.Empty(TargetAudit.Run(window));
            UiTree.Capture(window, "Correction-picker-320");
        });
    }

    private async Task<(Window Window, Navigator Navigator)> OpenCorrectionAsync(double width, double height, double textScale)
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 2).ConfigureAwait(true);
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
        await navigator.ShowTabAsync(Tab.History).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.All<Button>(window).Single(static button => button.DataContext is HistoryItem)).ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("EditWorkout"))).ConfigureAwait(true);
        return (window, navigator);
    }
}

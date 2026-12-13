using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-039 and AC-060 in a headless window: Progress builds a choice for the five exercises of the newest workouts and a
/// More button below them. The More button shows each exercise. Both meet the target and text rules.
/// </summary>
public sealed class ProgressExerciseChoiceViewTests : IDisposable
{
    private const int STRENGTH_SECTION = 2;
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task TheMoreButtonShowsEachExercise(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            await ProgressWorkouts.LiftsAsync(_workspace, "back-squat", "front-squat", "goblet-squat", "bench-press", "incline-dumbbell-press", "dumbbell-bench-press", "overhead-press").ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 640, textScale).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            string size = string.Create(CultureInfo.InvariantCulture, $"{textScale * 100:F0}");

            ProgressPage.ShowSection(window, STRENGTH_SECTION);

            Button more = UiTree.Find<Button>(window, UiTree.Text("MoreExercises"));
            RadioButton[] shown = ExerciseChoices(window);
            Assert.Equal(5, shown.Length);
            Assert.True(more.IsEffectivelyVisible);
            Assert.True(Top(more, window) > Top(shown[^1], window), "The More button is not below the exercises.");
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            more.BringIntoView();
            await UiTree.WaitAsync().ConfigureAwait(true);
            UiTree.Capture(window, "Progress-exercises-" + size);

            await UiTree.ClickAsync(more).ConfigureAwait(true);

            // The list can build the strength section again after More, so look for the button again.
            Assert.Equal(7, ExerciseChoices(window).Length);
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("MoreExercises")));
            Assert.True(window.FocusManager?.GetFocusedElement() is RadioButton { DataContext: ProgressChoice choice } && string.Equals(choice.Label, "Back squat", StringComparison.Ordinal), "The focus is not on the first exercise that More shows.");
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
        });
    }

    private static RadioButton[] ExerciseChoices(Window window)
    {
        return [.. UiTree.All<RadioButton>(window).Where(static choice => choice.IsEffectivelyVisible && string.Equals(choice.GroupName, nameof(ProgressViewModel.Exercises), StringComparison.Ordinal))];
    }

    private static double Top(Control control, Window window)
    {
        Point? origin = control.TranslatePoint(new Point(0, 0), window);
        _ = Assert.NotNull(origin);
        return origin.Value.Y;
    }
}

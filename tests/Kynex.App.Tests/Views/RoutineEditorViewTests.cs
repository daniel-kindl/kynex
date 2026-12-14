using System;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-060 and AC-062 in a headless window: in the routine editor, the focus stays on the moved or selected activity, and a
/// refused change shows its message next to the control that caused it, in view, as an assertive live region.
/// </summary>
public sealed class RoutineEditorViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task TheDeleteQuestionAndTheScheduleStatusMeetTheTargetAndTextRules(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, RoutineEditorViewModel editor) = await OpenEditorAsync(UiTree.NARROW, 640, textScale, planned: true).ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("DeleteRoutine"))).ConfigureAwait(true);
            _ = UiTree.Find<TextBlock>(window, Fill("DeleteRoutineTitle", "Legs"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            Assert.Empty(TargetAudit.LabelsNotInName(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Routine-delete-question-320-{textScale * 100:F0}"));

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("ConfirmDeleteRoutine"))).ConfigureAwait(true);

            Assert.True(editor.HasDeleteStatus);
            await UiTree.WaitAsync().ConfigureAwait(true);
            AssertInView(UiTree.Find<TextBlock>(window, UiTree.Text("RoutineScheduled")));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Routine-scheduled-320-{textScale * 100:F0}"));
        });
    }

    [Fact]
    public Task MoveKeepsTheFocusOnTheMovedActivity()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, RoutineEditorViewModel editor) = await OpenEditorAsync(UiTree.NARROW, 1200, 1).ConfigureAwait(true);
            await editor.AddExerciseAsync(TestWorkspace.Bench).ConfigureAwait(true);
            await editor.AddExerciseAsync(TestWorkspace.PullUp).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            string squat = editor.Activities[0].Name;
            Button down = UiTree.Find<Button>(window, Fill("MoveDownName", squat));
            _ = down.Focus(NavigationMethod.Tab);

            await UiTree.ClickAsync(down).ConfigureAwait(true);

            Assert.Equal(squat, editor.Activities[1].Name);
            Assert.Same(UiTree.Find<Button>(window, Fill("MoveDownName", squat)), window.FocusManager?.GetFocusedElement());

            // At the end of the list Move down is off, so the focus goes to Move up of the same activity.
            await UiTree.ClickAsync(UiTree.Find<Button>(window, Fill("MoveDownName", squat))).ConfigureAwait(true);

            Assert.Equal(squat, editor.Activities[2].Name);
            Assert.Same(UiTree.Find<Button>(window, Fill("MoveUpName", squat)), window.FocusManager?.GetFocusedElement());

            await UiTree.ClickAsync(UiTree.Find<Button>(window, Fill("MoveUpName", squat))).ConfigureAwait(true);

            Assert.Equal(squat, editor.Activities[1].Name);
            Assert.Same(UiTree.Find<Button>(window, Fill("MoveUpName", squat)), window.FocusManager?.GetFocusedElement());
        });
    }

    [Fact]
    public Task SelectKeepsTheFocusOnTheSelectedActivity()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, RoutineEditorViewModel editor) = await OpenEditorAsync(UiTree.NARROW, 1200, 1).ConfigureAwait(true);
            await editor.AddExerciseAsync(TestWorkspace.Bench).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            string squat = editor.Activities[0].Name;
            Button select = UiTree.Find<Button>(window, Fill("SelectActivityName", squat));
            _ = select.Focus(NavigationMethod.Tab);

            await UiTree.ClickAsync(select).ConfigureAwait(true);

            Assert.Equal(squat, editor.Selected?.Name);
            Assert.Same(UiTree.Find<Button>(window, Fill("SelectActivityName", squat)), window.FocusManager?.GetFocusedElement());
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task AnInvalidTargetOrRestShowsItsErrorNextToTheInputsInView(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, RoutineEditorViewModel editor) = await OpenEditorAsync(UiTree.NARROW, 640, textScale).ConfigureAwait(true);
            // The rest has no save button: it saves when its field loses the focus.
            TextBox restBox = UiTree.Find<TextBox>(window, UiTree.Text("RestLabel"));
            restBox.BringIntoView();
            _ = restBox.Focus();
            await UiTree.WaitAsync().ConfigureAwait(true);
            editor.RestText = "not a time";
            _ = UiTree.Find<Button>(window, UiTree.Text("AddTarget")).Focus();
            await UiTree.WaitAsync().ConfigureAwait(true);

            TextBlock rest = UiTree.Find<TextBlock>(window, UiTree.Text("StatusInvalidRest"));
            Assert.Equal(Avalonia.Automation.AutomationLiveSetting.Assertive, Avalonia.Automation.AutomationProperties.GetLiveSetting(rest));
            AssertInView(rest);
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Routine-rest-error-320-{textScale * 100:F0}"));

            Button saveTarget = UiTree.Find<Button>(window, UiTree.Text("AddTarget"));
            saveTarget.BringIntoView();
            editor.Entry.WeightText = "heavy";
            editor.Entry.RepsText = "5";

            await UiTree.ClickAsync(saveTarget).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("StatusInvalidRest")));
            AssertInView(UiTree.Find<TextBlock>(window, UiTree.Text("StatusInvalidSet")));
        });
    }

    private static void AssertInView(Control control)
    {
        ScrollViewer viewer = control.FindAncestorOfType<ScrollViewer>()!;
        Point? top = control.TranslatePoint(default, viewer);
        _ = Assert.NotNull(top);
        Assert.InRange(top.Value.Y, 0, viewer.Viewport.Height - control.Bounds.Height);
        Assert.True(control.IsEffectivelyVisible);
    }

    private static string Fill(string key, string value)
    {
        return UiTree.Text(key).Replace("{0}", value, StringComparison.Ordinal);
    }

    private async Task<Guid> RoutineAsync(string name)
    {
        Guid routineId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.CreateAsync(routineId, name, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.AddActivityAsync(routineId, Guid.NewGuid(), TestWorkspace.Squat, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        return routineId;
    }

    private async Task<(Window Window, RoutineEditorViewModel Editor)> OpenEditorAsync(double width, double height, double textScale, bool planned = false)
    {
        Guid routineId = planned
            ? await _workspace.PlanAsync("Legs", DayOfWeek.Monday, time: null).ConfigureAwait(true)
            : await RoutineAsync("Legs").ConfigureAwait(true);
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
        await navigator.ShowTabAsync(Tab.Workouts).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.Find<Button>(window, Fill("EditRoutineName", "Legs"))).ConfigureAwait(true);
        RoutineEditorViewModel editor = Assert.IsType<RoutineEditorViewModel>(navigator.Current);
        Assert.Equal(routineId, editor.RoutineId);
        return (window, editor);
    }
}

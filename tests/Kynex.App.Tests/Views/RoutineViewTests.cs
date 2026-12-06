using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Input;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-007, AC-027, AC-058, AC-060 and AC-063 in a headless window: the routine list and the routine editor meet the
/// target rules, have names and labels, and fit with the largest font. Each overlay takes the focus, and the focus goes
/// back when it closes. Back from the editor puts the focus on the row of the routine.
/// </summary>
public sealed class RoutineViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 1)]
    [InlineData(UiTree.WIDE, 1)]
    [InlineData(UiTree.NARROW, 2)]
    public Task TheRoutineListMeetsTheTargetAndTextRules(double width, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            _ = await RoutineAsync("Upper body strength with a long name").ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, 1200, textScale).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Workouts).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            _ = UiTree.Find<Button>(window, Fill("EditRoutineName", "Upper body strength with a long name"));
            _ = UiTree.Find<Button>(window, Fill("StartRoutineName", "Upper body strength with a long name"));
            _ = UiTree.Find<Button>(window, UiTree.Text("NewRoutine"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            Assert.Empty(TargetAudit.LabelsNotInName(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Routines-{width:F0}-{textScale * 100:F0}"));
        });
    }

    [Fact]
    public Task NewRoutineMovesTheFocusIntoTheSheetThenTheEditorAndBackToTheRow()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 640, 1).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Workouts).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            WorkoutsViewModel workouts = Assert.IsType<WorkoutsViewModel>(navigator.Current);

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("NewRoutine"))).ConfigureAwait(true);

            Assert.Same(UiTree.Find<TextBox>(window, UiTree.Text("RoutineNameLabel")), window.FocusManager?.GetFocusedElement());
            Assert.False(UiTree.Has<Button>(window, UiTree.Text("StartFreeWorkout")));
            Assert.Empty(TargetAudit.Run(window));
            UiTree.Capture(window, "Routine-new-320");

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("CloseSheet"))).ConfigureAwait(true);
            Assert.Same(UiTree.Find<Button>(window, UiTree.Text("NewRoutine")), window.FocusManager?.GetFocusedElement());

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("NewRoutine"))).ConfigureAwait(true);
            workouts.NameSheet.NameText = "Push day";
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("CreateRoutine"))).ConfigureAwait(true);

            _ = Assert.IsType<RoutineEditorViewModel>(navigator.Current);
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("RoutineEmpty"));
            Assert.Same(UiTree.Find<Button>(window, UiTree.Text("Back")), window.FocusManager?.GetFocusedElement());
            Assert.Empty(TargetAudit.Run(window));
            UiTree.Capture(window, "Routine-empty-320");

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Back"))).ConfigureAwait(true);

            Assert.Same(workouts, navigator.Current);
            Assert.Same(UiTree.Find<Button>(window, Fill("EditRoutineName", "Push day")), window.FocusManager?.GetFocusedElement());
        });
    }

    [Theory]
    [InlineData(UiTree.NARROW, 2400, 1)]
    [InlineData(UiTree.WIDE, 2400, 1)]
    [InlineData(UiTree.NARROW, 4000, 2)]
    public Task TheEditorWithTargetsMeetsTheTargetAndTextRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, RoutineEditorViewModel editor) = await OpenEditorAsync(width, height, textScale).ConfigureAwait(true);
            editor.Entry.WeightText = "100";
            editor.Entry.RepsText = "5";
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("AddTarget"))).ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("TargetsTitle"));
            _ = UiTree.Find<Button>(window, Fill("CorrectTargetName", Fill("TargetNumber", "1")));
            _ = UiTree.Find<TextBox>(window, UiTree.Text("RestLabel"));
            _ = UiTree.Find<Button>(window, UiTree.Text("DeleteRoutine"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            Assert.Empty(TargetAudit.LabelsNotInName(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Routine-editor-{width:F0}-{textScale * 100:F0}"));
        });
    }

    [Fact]
    public Task AQuestionTakesTheFocusAndCancelGivesItBackToTheRemoveButton()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, RoutineEditorViewModel editor) = await OpenEditorAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            Button remove = UiTree.All<Button>(window).Single(button => button.Command == editor.Activities[0].RemoveCommand);
            _ = remove.Focus(NavigationMethod.Tab);

            await UiTree.ClickAsync(remove).ConfigureAwait(true);

            Assert.True(editor.HasConfirmation);
            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("ActivitiesTitle")));
            Assert.Same(UiTree.Find<Button>(window, UiTree.Text("Cancel")), window.FocusManager?.GetFocusedElement());
            _ = UiTree.Find<Button>(window, UiTree.Text("ConfirmRemoveRoutineActivity"));
            Assert.Empty(TargetAudit.Run(window));
            UiTree.Capture(window, "Routine-remove-question-320");

            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Cancel"))).ConfigureAwait(true);

            Assert.Same(remove, window.FocusManager?.GetFocusedElement());
            _ = Assert.Single(editor.Activities);
        });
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

            Assert.True(editor.HasStatus);
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("RoutineScheduled"));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Routine-scheduled-320-{textScale * 100:F0}"));
        });
    }

    [Fact]
    public Task ThePickerTakesTheFocusAndAnAddGivesItBackToAddExercise()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, RoutineEditorViewModel editor) = await OpenEditorAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            Button add = UiTree.Find<Button>(window, UiTree.Text("AddExercise"));
            _ = add.Focus(NavigationMethod.Tab);

            await UiTree.ClickAsync(add).ConfigureAwait(true);

            Assert.True(editor.IsPickerOpen);
            Assert.Same(UiTree.Find<TextBox>(window, UiTree.Text("SearchExercises")), window.FocusManager?.GetFocusedElement());
            Assert.Empty(TargetAudit.Run(window));
            UiTree.Capture(window, "Routine-picker-320");

            await UiTree.ClickAsync(UiTree.Find<Button>(window, Fill("AddActivityName", "Bench press"))).ConfigureAwait(true);

            Assert.False(editor.IsPickerOpen);
            Assert.Equal(2, editor.Activities.Count);
            Assert.Same(add, window.FocusManager?.GetFocusedElement());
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

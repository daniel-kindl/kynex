using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-007, UC-01 and AC-006 (`UI`): the routine editor adds, removes and reorders the activities of a routine, and changes
/// their targets and their rest. Each change is in the store after a restart. A workout from the routine gets the new
/// order and targets, and an edit never changes an earlier workout.
/// </summary>
public sealed class RoutineEditorTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();
    private Guid _routineId;

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task AnExerciseFromThePickerBecomesTheLastActivityAndIsSelected()
    {
        RoutineEditorViewModel editor = await OpenEditorAsync();

        await editor.OpenPickerCommand.ExecuteAsync();
        Assert.True(editor.IsPickerOpen);
        Assert.False(editor.ShowsEditor);
        await PickAsync(editor, "Bench press");

        Assert.False(editor.IsPickerOpen);
        Assert.Equal(["Back squat", "Bench press"], editor.Activities.Select(static activity => activity.Name), StringComparer.Ordinal);
        Assert.Same(editor.Activities[1], editor.Selected);
        Assert.True(editor.Activities[1].IsSelected);
        Assert.True(editor.HasNoTargets);
        Routine stored = await FindAsync();
        Assert.Equal(TestWorkspace.Bench, stored.Activities[1].Exercise!.ExerciseId);
    }

    [Fact]
    public async Task BackClosesThePickerAndAddsNothing()
    {
        RoutineEditorViewModel editor = await OpenEditorAsync();
        await editor.OpenPickerCommand.ExecuteAsync();

        Assert.True(await _navigator.GoBackAsync());

        Assert.Same(editor, _navigator.Current);
        Assert.False(editor.IsPickerOpen);
        _ = Assert.Single((await FindAsync()).Activities);
    }

    [Fact]
    public async Task MoveUpAndDownChangeTheStoredOrder()
    {
        RoutineEditorViewModel editor = await OpenEditorAsync();
        await editor.AddExerciseAsync(TestWorkspace.Bench);
        await editor.AddExerciseAsync(TestWorkspace.PullUp);
        Assert.False(editor.Activities[0].MoveUpCommand.CanExecute(parameter: null));
        Assert.False(editor.Activities[2].MoveDownCommand.CanExecute(parameter: null));

        await editor.Activities[2].MoveUpCommand.ExecuteAsync();
        await editor.Activities[0].MoveDownCommand.ExecuteAsync();

        string[] expected = ["Pull-up", "Back squat", "Bench press"];
        Assert.Equal(expected, editor.Activities.Select(static activity => activity.Name), StringComparer.Ordinal);
        _workspace.Restart();
        Assert.Equal(expected, (await FindAsync()).Activities.Select(static activity => activity.Exercise!.Name), StringComparer.Ordinal);
    }

    [Fact]
    public async Task RemoveAsksFirstAndCancelOrBackKeepsTheActivity()
    {
        RoutineEditorViewModel editor = await OpenEditorAsync();
        await editor.AddExerciseAsync(TestWorkspace.Bench);

        await editor.Activities[0].RemoveCommand.ExecuteAsync();
        Assert.Equal("[RemoveRoutineActivityTitle]", editor.Confirmation!.Title);
        Assert.Equal("[ConfirmRemoveRoutineActivity]", editor.Confirmation.ConfirmLabel);
        await editor.Confirmation.CancelCommand.ExecuteAsync();
        await editor.Activities[0].RemoveCommand.ExecuteAsync();
        Assert.True(await _navigator.GoBackAsync());
        Assert.Equal(2, (await FindAsync()).Activities.Count);

        await editor.Activities[0].RemoveCommand.ExecuteAsync();
        await editor.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.Equal(["Bench press"], editor.Activities.Select(static activity => activity.Name), StringComparer.Ordinal);
        Assert.Same(editor.Activities[0], editor.Selected);
        Assert.Equal(["Bench press"], (await FindAsync()).Activities.Select(static activity => activity.Exercise!.Name), StringComparer.Ordinal);
    }

    [Fact]
    public async Task TargetsAreAddedCorrectedAndRemovedInTheDisplayUnit()
    {
        await _workspace.Services.Settings.SetDisplayUnitsAsync(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Kilometres), TestWorkspace.Cancel);
        RoutineEditorViewModel editor = await OpenEditorAsync();
        Assert.Equal("[AddTarget]", editor.SaveTargetLabel);

        editor.Entry.WeightText = "225";
        editor.Entry.RepsText = "5";
        await editor.SaveTargetCommand.ExecuteAsync();
        editor.Entry.WeightText = "245";
        editor.Entry.RepsText = "3";
        await editor.SaveTargetCommand.ExecuteAsync();

        Assert.Equal(["225 lb × 5", "245 lb × 3"], editor.Targets.Select(static target => target.Values), StringComparer.Ordinal);
        Assert.Equal(["[TargetNumber]", "[TargetNumber]"], editor.Targets.Select(static target => target.Number), StringComparer.Ordinal);

        await editor.Targets[0].EditCommand.ExecuteAsync();
        Assert.True(editor.IsEditingTarget);
        Assert.Equal("[SaveTarget]", editor.SaveTargetLabel);
        Assert.Equal("225", editor.Entry.WeightText);
        editor.Entry.RepsText = "6";
        await editor.SaveTargetCommand.ExecuteAsync();
        Assert.False(editor.IsEditingTarget);

        await editor.Targets[1].RemoveCommand.ExecuteAsync();
        Assert.Equal("[RemoveTargetTitle]", editor.Confirmation!.Title);
        await editor.Confirmation.ConfirmCommand.ExecuteAsync();

        RoutineActivity squat = (await FindAsync()).Activities[0];
        SetMeasurement target = Assert.Single(squat.Targets);
        Assert.Equal(6, target.Repetitions!.Count);
        Assert.Equal(102.058m, decimal.Round(target.Weight!.Kilograms, 3, MidpointRounding.AwayFromZero));
        Assert.Equal("[RoutineTargets]", editor.Activities[0].Detail);
    }

    [Fact]
    public async Task CancelStopsTheCorrectionOfATargetAndChangesNothing()
    {
        RoutineEditorViewModel editor = await OpenEditorAsync();
        editor.Entry.WeightText = "100";
        editor.Entry.RepsText = "5";
        await editor.SaveTargetCommand.ExecuteAsync();
        await editor.Targets[0].EditCommand.ExecuteAsync();
        editor.Entry.RepsText = "8";

        await editor.CancelTargetCommand.ExecuteAsync();

        Assert.False(editor.IsEditingTarget);
        Assert.Equal(5, (await FindAsync()).Activities[0].Targets.Single().Repetitions!.Count);
    }

    [Fact]
    public async Task AnInvalidTargetShowsAStatusAndStoresNothing()
    {
        RoutineEditorViewModel editor = await OpenEditorAsync();
        editor.Entry.WeightText = "heavy";
        editor.Entry.RepsText = "5";

        await editor.SaveTargetCommand.ExecuteAsync();

        Assert.Equal("[StatusInvalidSet]", editor.TargetStatus);
        Assert.False(editor.HasStatus);
        Assert.Empty((await FindAsync()).Activities[0].Targets);
        Assert.Equal("heavy", editor.Entry.WeightText);
    }

    [Fact]
    public async Task SelectingAnotherActivityHidesTheTargetAndRestMessages()
    {
        RoutineEditorViewModel editor = await OpenEditorAsync();
        await editor.AddExerciseAsync(TestWorkspace.Bench);
        editor.Entry.WeightText = "heavy";
        editor.Entry.RepsText = "5";
        await editor.SaveTargetCommand.ExecuteAsync();
        Assert.True(editor.HasTargetStatus);

        await editor.Activities[0].SelectCommand.ExecuteAsync();

        Assert.False(editor.HasTargetStatus);
        editor.RestText = "not a time";
        await editor.SaveRestCommand.ExecuteAsync();
        Assert.True(editor.HasRestStatus);

        await editor.Activities[1].SelectCommand.ExecuteAsync();

        Assert.False(editor.HasRestStatus);
    }

    [Fact]
    public async Task TheRestIsSavedAndClearedAndAnInvalidRestShowsAStatus()
    {
        RoutineEditorViewModel editor = await OpenEditorAsync();
        Assert.Equal("[RestUsesDefault]", editor.RestStateText);

        editor.RestText = "1:30";
        await editor.SaveRestCommand.ExecuteAsync();
        Assert.Equal(TimeSpan.FromSeconds(90), (await FindAsync()).Activities[0].Rest);
        Assert.Equal("[RestIs]", editor.RestStateText);
        Assert.Equal("1:30", editor.RestText);

        editor.RestText = "not a time";
        await editor.SaveRestCommand.ExecuteAsync();
        Assert.Equal("[StatusInvalidRest]", editor.RestStatus);
        Assert.False(editor.HasStatus);
        Assert.False(editor.HasTargetStatus);
        editor.RestText = "24:00:01";
        await editor.SaveRestCommand.ExecuteAsync();
        Assert.Equal("[StatusInvalidRest]", editor.RestStatus);
        Assert.Equal(TimeSpan.FromSeconds(90), (await FindAsync()).Activities[0].Rest);

        await editor.UseDefaultRestCommand.ExecuteAsync();
        Assert.Null((await FindAsync()).Activities[0].Rest);
        Assert.Equal(string.Empty, editor.RestText);
        Assert.False(editor.HasStatus);
        Assert.False(editor.HasRestStatus);
    }

    [Fact]
    public async Task AFailedChangeShowsAStatusAndKeepsTheTypedValues()
    {
        RoutineEditorViewModel editor = await OpenEditorAsync();
        editor.Entry.WeightText = "100";
        editor.Entry.RepsText = "5";
        _workspace.Sessions.FailUpdates = true;

        await editor.SaveTargetCommand.ExecuteAsync();

        Assert.Equal("[StatusSaveFailed]", editor.TargetStatus);
        Assert.False(editor.HasStatus);
        Assert.Equal("100", editor.Entry.WeightText);
        Assert.Empty((await FindAsync()).Activities[0].Targets);
    }

    [Fact]
    public async Task AWorkoutFromTheEditedRoutineGetsTheNewOrderAndTargetsAndAnEarlierWorkoutStays()
    {
        RoutineEditorViewModel editor = await OpenEditorAsync();
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid earlier = (await sessions.StartFromRoutineAsync(_routineId, TestWorkspace.Cancel)).Session!.Id;
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(earlier, TestWorkspace.Cancel)).Outcome);
        await _workspace.WhenSettledAsync();
        WorkoutSession before = (await sessions.FindAsync(earlier, TestWorkspace.Cancel))!;
        await editor.AddExerciseAsync(TestWorkspace.Bench);
        editor.Entry.WeightText = "80";
        editor.Entry.RepsText = "8";
        await editor.SaveTargetCommand.ExecuteAsync();
        await editor.Activities[1].MoveUpCommand.ExecuteAsync();
        _workspace.Restart();

        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator));
        await navigator.ShowTabAsync(Tab.Workouts);
        await Assert.Single(Assert.IsType<WorkoutsViewModel>(navigator.Current).Routines).StartCommand.ExecuteAsync();

        WorkoutSession started = (await _workspace.Services.Sessions.FindOpenAsync(TestWorkspace.Cancel))!;
        Assert.Equal(["Bench press", "Back squat"], started.Activities.Select(static activity => activity.ExerciseName), StringComparer.Ordinal);
        Assert.Equal(80m, started.Activities[0].Targets.Single().Weight!.Kilograms);
        WorkoutSession after = (await _workspace.Services.Sessions.FindAsync(earlier, TestWorkspace.Cancel))!;
        Assert.Equal(before.Activities.Select(static activity => activity.ExerciseName), after.Activities.Select(static activity => activity.ExerciseName), StringComparer.Ordinal);
        Assert.Equal(before.Revision, after.Revision);
    }

    private static async Task PickAsync(RoutineEditorViewModel editor, string name)
    {
        await editor.Picker.Results.Single(choice => string.Equals(choice.Name, name, StringComparison.Ordinal)).PickCommand.ExecuteAsync().ConfigureAwait(false);
    }

    private async Task<RoutineEditorViewModel> OpenEditorAsync()
    {
        _routineId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.CreateAsync(_routineId, "Legs", TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.AddActivityAsync(_routineId, Guid.NewGuid(), TestWorkspace.Squat, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowRoutineEditorAsync(_routineId).ConfigureAwait(false);
        return Assert.IsType<RoutineEditorViewModel>(_navigator.Current);
    }

    private async Task<Routine> FindAsync()
    {
        Routine? routine = await _workspace.Services.Routines.FindAsync(_routineId, TestWorkspace.Cancel).ConfigureAwait(false);
        return Assert.IsType<Routine>(routine);
    }
}

using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-058, AC-063 and AC-013 (`UI`): Workouts creates a routine and opens it in the editor. The editor renames and
/// deletes the routine. A delete asks first, and Cancel or back keeps the routine. Back from the editor returns to
/// Workouts with the focus on the row of the routine.
/// </summary>
public sealed class RoutineListTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task NewRoutineAsksForANameAndOpensTheEmptyRoutineInTheEditor()
    {
        WorkoutsViewModel workouts = await ShowWorkoutsAsync();

        await workouts.NewRoutineCommand.ExecuteAsync();
        Assert.True(workouts.NameSheet.IsOpen);
        Assert.True(workouts.HasOverlay);
        Assert.False(workouts.ShowsList);
        workouts.NameSheet.NameText = " Push day ";
        await workouts.NameSheet.SaveCommand.ExecuteAsync();

        RoutineEditorViewModel editor = Assert.IsType<RoutineEditorViewModel>(_navigator.Current);
        Assert.Equal("Push day", editor.TitleText);
        Assert.True(editor.IsEmpty);
        Assert.False(workouts.NameSheet.IsOpen);
        Routine stored = Assert.Single(await _workspace.Services.Routines.ListAsync(TestWorkspace.Cancel));
        Assert.Equal(editor.RoutineId, stored.Id);
        Assert.Equal("Push day", stored.Name);
    }

    [Fact]
    public async Task BackFromTheEditorReturnsToWorkoutsWithTheFocusOnTheRoutine()
    {
        WorkoutsViewModel workouts = await ShowWorkoutsAsync();
        await workouts.NewRoutineCommand.ExecuteAsync();
        workouts.NameSheet.NameText = "Push day";
        await workouts.NameSheet.SaveCommand.ExecuteAsync();

        Assert.True(await _navigator.GoBackAsync());

        Assert.Same(workouts, _navigator.Current);
        RoutineItem item = Assert.Single(workouts.Routines);
        Assert.Equal("Push day", item.Name);
        Assert.Same(item, workouts.FocusTarget);
        Assert.Equal(Tab.Workouts, _navigator.SelectedTab);
    }

    [Fact]
    public async Task BackAndCloseShutTheNameSheetAndCreateNothing()
    {
        WorkoutsViewModel workouts = await ShowWorkoutsAsync();
        await workouts.NewRoutineCommand.ExecuteAsync();
        workouts.NameSheet.NameText = "Push day";

        Assert.True(await _navigator.GoBackAsync());

        Assert.Same(workouts, _navigator.Current);
        Assert.False(workouts.NameSheet.IsOpen);
        Assert.True(workouts.ShowsList);
        Assert.Empty(await _workspace.Services.Routines.ListAsync(TestWorkspace.Cancel));
    }

    [Fact]
    public async Task EditOnARowOpensTheEditorWithTheActivities()
    {
        Guid routineId = await RoutineAsync("Legs");
        WorkoutsViewModel workouts = await ShowWorkoutsAsync();
        RoutineItem legs = Assert.Single(workouts.Routines);
        Assert.Equal("[EditRoutineName]", legs.EditName);

        await legs.EditCommand!.ExecuteAsync();

        RoutineEditorViewModel editor = Assert.IsType<RoutineEditorViewModel>(_navigator.Current);
        Assert.Equal(routineId, editor.RoutineId);
        Assert.Equal("Legs", editor.TitleText);
        Assert.Equal(["Back squat"], editor.Activities.Select(static activity => activity.Name), StringComparer.Ordinal);
    }

    [Fact]
    public async Task RenameStoresTheNewNameAndWorkoutsShowsItAfterBack()
    {
        Guid routineId = await RoutineAsync("Legs");
        RoutineEditorViewModel editor = await OpenEditorAsync();

        await editor.RenameCommand.ExecuteAsync();
        Assert.True(editor.NameSheet.IsOpen);
        Assert.Equal("Legs", editor.NameSheet.NameText);
        editor.NameSheet.NameText = "Leg day";
        await editor.NameSheet.SaveCommand.ExecuteAsync();

        Assert.False(editor.NameSheet.IsOpen);
        Assert.Equal("Leg day", editor.TitleText);
        Assert.Equal("Leg day", (await _workspace.Services.Routines.FindAsync(routineId, TestWorkspace.Cancel))!.Name);
        Assert.True(await _navigator.GoBackAsync());
        Assert.Equal("Leg day", Assert.Single(Assert.IsType<WorkoutsViewModel>(_navigator.Current).Routines).Name);
    }

    [Fact]
    public async Task AFailedRenameKeepsTheSheetTheNameAndTheRoutine()
    {
        Guid routineId = await RoutineAsync("Legs");
        RoutineEditorViewModel editor = await OpenEditorAsync();
        await editor.RenameCommand.ExecuteAsync();
        editor.NameSheet.NameText = "Leg day";
        _workspace.Sessions.FailUpdates = true;

        await editor.NameSheet.SaveCommand.ExecuteAsync();

        Assert.True(editor.NameSheet.IsOpen);
        Assert.Equal("Leg day", editor.NameSheet.NameText);
        Assert.Equal("[StatusSaveFailed]", editor.NameSheet.NameError);
        Assert.Equal("Legs", editor.TitleText);
        Assert.Equal("Legs", (await _workspace.Services.Routines.FindAsync(routineId, TestWorkspace.Cancel))!.Name);
    }

    [Fact]
    public async Task DeleteAsksFirstAndCancelOrBackKeepsTheRoutine()
    {
        Guid routineId = await RoutineAsync("Legs");
        RoutineEditorViewModel editor = await OpenEditorAsync();

        await editor.DeleteCommand.ExecuteAsync();
        Assert.True(editor.HasConfirmation);
        Assert.Equal("[DeleteRoutineTitle]", editor.Confirmation!.Title);
        Assert.Equal("[ConfirmDeleteRoutine]", editor.Confirmation.ConfirmLabel);
        Assert.True(editor.Confirmation.IsDestructive);
        await editor.Confirmation.CancelCommand.ExecuteAsync();
        Assert.False(editor.HasConfirmation);

        await editor.DeleteCommand.ExecuteAsync();
        Assert.True(await _navigator.GoBackAsync());

        Assert.Same(editor, _navigator.Current);
        Assert.False(editor.HasConfirmation);
        Assert.NotNull(await _workspace.Services.Routines.FindAsync(routineId, TestWorkspace.Cancel));
    }

    [Fact]
    public async Task ConfirmDeletesTheRoutineAndReturnsToWorkouts()
    {
        Guid routineId = await RoutineAsync("Legs");
        Guid sessionId = await FinishedWorkoutFromAsync(routineId);
        RoutineEditorViewModel editor = await OpenEditorAsync();

        await editor.DeleteCommand.ExecuteAsync();
        await editor.Confirmation!.ConfirmCommand.ExecuteAsync();

        WorkoutsViewModel workouts = Assert.IsType<WorkoutsViewModel>(_navigator.Current);
        Assert.Empty(workouts.Routines);
        Assert.True(workouts.IsEmpty);
        Assert.Null(workouts.FocusTarget);
        Assert.Null(await _workspace.Services.Routines.FindAsync(routineId, TestWorkspace.Cancel));
        WorkoutSession kept = (await _workspace.Services.Sessions.FindAsync(sessionId, TestWorkspace.Cancel))!;
        Assert.Equal(WorkoutSessionState.Completed, kept.State);
        _ = Assert.Single(kept.Activities);
    }

    [Fact]
    public async Task APlannedRoutineStaysAndTheEditorSaysWhy()
    {
        Guid routineId = await _workspace.PlanAsync("Legs", DayOfWeek.Monday, time: null);
        RoutineEditorViewModel editor = await OpenEditorAsync();

        await editor.DeleteCommand.ExecuteAsync();
        await editor.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.Same(editor, _navigator.Current);
        Assert.Equal("[RoutineScheduled]", editor.DeleteStatus);
        Assert.False(editor.HasStatus);
        Assert.NotNull(await _workspace.Services.Routines.FindAsync(routineId, TestWorkspace.Cancel));
    }

    private async Task<WorkoutsViewModel> ShowWorkoutsAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowTabAsync(Tab.Workouts).ConfigureAwait(false);
        return Assert.IsType<WorkoutsViewModel>(_navigator.Current);
    }

    private async Task<RoutineEditorViewModel> OpenEditorAsync()
    {
        WorkoutsViewModel workouts = await ShowWorkoutsAsync().ConfigureAwait(false);
        await Assert.Single(workouts.Routines).EditCommand!.ExecuteAsync().ConfigureAwait(false);
        return Assert.IsType<RoutineEditorViewModel>(_navigator.Current);
    }

    private async Task<Guid> RoutineAsync(string name)
    {
        Guid routineId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.CreateAsync(routineId, name, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await _workspace.Services.Routines.AddActivityAsync(routineId, Guid.NewGuid(), TestWorkspace.Squat, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        return routineId;
    }

    private async Task<Guid> FinishedWorkoutFromAsync(Guid routineId)
    {
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartFromRoutineAsync(routineId, TestWorkspace.Cancel).ConfigureAwait(false)).Session!.Id;
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        await _workspace.WhenSettledAsync().ConfigureAwait(false);
        return sessionId;
    }
}

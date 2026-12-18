using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// R8 (UI): the active strength workout records, corrects and removes sets, edits
/// activities, and keeps each change after a restart. Destructive actions need a named confirmation.
/// </summary>
public sealed class ActiveStrengthTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private Navigator? _navigator;

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task AnExerciseFromTheSearchIsAddedAndSelected()
    {
        ActiveWorkoutViewModel active = await StartFreeAsync();

        await active.OpenPickerCommand.ExecuteAsync();
        Assert.True(active.IsPickerOpen);
        await active.Picker.SearchAsync("squat");
        ExerciseChoice choice = active.Picker.Results.Single(static item => string.Equals(item.Name, "Back squat", StringComparison.Ordinal));
        await choice.PickCommand.ExecuteAsync();

        Assert.False(active.IsPickerOpen);
        ActivityItem activity = Assert.Single(active.Activities);
        Assert.Equal("Back squat", activity.Name);
        Assert.Same(activity, active.Selected);
        Assert.True(active.Entry.ShowWeight);
        Assert.True(active.Entry.ShowReps);
        Assert.False(active.Entry.ShowDuration);
    }

    [Fact]
    public async Task ASearchShowsOnlyTheFoundExercises()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await active.OpenPickerCommand.ExecuteAsync();
        Assert.True(active.Picker.HasRecentChoices);
        Assert.True(active.Picker.HasCardioChoices);

        active.Picker.SearchText = "squat";
        await active.Picker.SearchAsync("squat");

        Assert.False(active.Picker.HasRecentChoices);
        Assert.False(active.Picker.HasCardioChoices);
        Assert.Contains(active.Picker.Results, static choice => string.Equals(choice.Name, "Back squat", StringComparison.Ordinal));
    }

    [Fact]
    public async Task CompleteSetRecordsTheTypedValuesInTheCanonicalUnit()
    {
        await _workspace.Services.Settings.SetDisplayUnitsAsync(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Kilometres), TestWorkspace.Cancel);
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        active.Entry.WeightText = "225";
        active.Entry.RepsText = "5";

        await active.CompleteSetCommand.ExecuteAsync();

        WorkingSet set = Assert.Single(Assert.Single((await SessionAsync(active)).Activities).Sets);
        Assert.Equal(225m * 0.45359237m, set.Measurement.Weight!.Kilograms);
        Assert.Equal(5, set.Measurement.Repetitions!.Count);
        SetItem shown = Assert.Single(active.Selected!.Sets);
        Assert.Equal("225 lb × 5", shown.Values);
        Assert.Equal("225", active.Entry.WeightText);
        Assert.False(active.HasStatus);
    }

    [Fact]
    public async Task ACompletedSetStartsTheRestThatCountsDownWithoutAWrite()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        Assert.True(active.HasRest);
        Assert.Equal("1:30", active.RestText);

        _workspace.Clock.Advance(TimeSpan.FromSeconds(30));
        active.Tick();

        Assert.Equal("1:00", active.RestText);
        await active.AddRestCommand.ExecuteAsync();
        Assert.Equal("1:15", active.RestText);
        await active.SubtractRestCommand.ExecuteAsync();
        Assert.Equal("1:00", active.RestText);
        await active.SkipRestCommand.ExecuteAsync();
        Assert.False(active.HasRest);
        Assert.Null((await SessionAsync(active)).Rest);
    }

    [Fact]
    public async Task TheRestEndsWhenItsTimeIsOver()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        Assert.True(active.ShowsRest);

        _workspace.Clock.Advance(TimeSpan.FromSeconds(91));
        active.Tick();

        Assert.True(active.IsRestOver);
        Assert.Equal("0:00", active.RestText);
        Assert.False(active.ShowsRest);
    }

    [Fact]
    public async Task TheEndOfARestThatCountsDownPlaysTheAlertOnce()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");

        _workspace.Clock.Advance(TimeSpan.FromSeconds(89));
        active.Tick();
        Assert.Equal(0, _workspace.RestAlert.Plays);

        _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
        active.Tick();
        Assert.Equal(0, _workspace.RestAlert.Plays);

        _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
        active.Tick();
        Assert.Equal(1, _workspace.RestAlert.Plays);

        _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
        active.Tick();
        Assert.Equal(1, _workspace.RestAlert.Plays);
    }

    [Fact]
    public async Task ARestThatEndedWhileTheScreenDidNotTickPlaysNoAlert()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        active.Tick();

        _workspace.Clock.Advance(TimeSpan.FromMinutes(5));
        active.Tick();

        Assert.True(active.IsRestOver);
        Assert.Equal(0, _workspace.RestAlert.Plays);
    }

    [Fact]
    public async Task ASkippedRestPlaysNoAlert()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        _workspace.Clock.Advance(TimeSpan.FromSeconds(89));
        active.Tick();

        await active.SkipRestCommand.ExecuteAsync();
        _workspace.Clock.Advance(TimeSpan.FromSeconds(1));
        active.Tick();

        Assert.Equal(0, _workspace.RestAlert.Plays);
    }

    [Fact]
    public async Task TheSteppersChangeTheValuesByTheStepOfTheUnitAndNeverBelowZero()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        active.Entry.WeightText = "100";
        active.Entry.RepsText = "1";

        active.Entry.IncreaseWeightCommand.Execute(parameter: null);
        Assert.Equal("102.5", active.Entry.WeightText);
        active.Entry.DecreaseRepsCommand.Execute(parameter: null);
        active.Entry.DecreaseRepsCommand.Execute(parameter: null);
        Assert.Equal("0", active.Entry.RepsText);
        active.Entry.IncreaseRepsCommand.Execute(parameter: null);
        Assert.Equal("1", active.Entry.RepsText);
        active.Entry.WeightText = "1";
        active.Entry.DecreaseWeightCommand.Execute(parameter: null);
        Assert.Equal("0", active.Entry.WeightText);
    }

    [Fact]
    public async Task ThePoundStepIsFivePounds()
    {
        await _workspace.Services.Settings.SetDisplayUnitsAsync(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Kilometres), TestWorkspace.Cancel);
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        active.Entry.WeightText = "135";

        active.Entry.IncreaseWeightCommand.Execute(parameter: null);

        Assert.Equal("140", active.Entry.WeightText);
    }

    [Fact]
    public async Task AnInvalidValueShowsAStatusKeepsTheTypedValuesAndRecordsNothing()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        active.Entry.WeightText = "heavy";
        active.Entry.RepsText = "5";

        await active.CompleteSetCommand.ExecuteAsync();

        Assert.True(active.HasInputStatus);
        Assert.Equal("heavy", active.Entry.WeightText);
        Assert.Empty(Assert.Single((await SessionAsync(active)).Activities).Sets);
    }

    [Fact]
    public async Task ACorrectedSetKeepsItsPlaceAndGetsTheNewValues()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        await CompleteAsync(active, "100", "5");
        SetItem first = active.Selected!.Sets[0];

        await first.EditCommand.ExecuteAsync();
        Assert.Same(first, active.EditingSet);
        Assert.True(active.IsCorrecting);
        active.Entry.WeightText = "105";
        await active.CompleteSetCommand.ExecuteAsync();

        Assert.False(active.IsCorrecting);
        WorkingSet[] sets = [.. Assert.Single((await SessionAsync(active)).Activities).Sets];
        Assert.Equal(first.SetId, sets[0].Id);
        Assert.Equal(105m, sets[0].Measurement.Weight!.Kilograms);
        Assert.Equal(100m, sets[1].Measurement.Weight!.Kilograms);
    }

    [Fact]
    public async Task ACanceledCorrectionChangesNothing()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();
        active.Entry.WeightText = "500";

        await active.CancelEditCommand.ExecuteAsync();

        Assert.False(active.IsCorrecting);
        Assert.Equal(100m, Assert.Single(Assert.Single((await SessionAsync(active)).Activities).Sets).Measurement.Weight!.Kilograms);
    }

    [Fact]
    public async Task ASetIsRemovedOnlyAfterANamedConfirmation()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");

        await active.Selected!.Sets[0].RemoveCommand.ExecuteAsync();
        Confirmation confirmation = Assert.IsType<Confirmation>(active.Confirmation);
        Assert.True(confirmation.IsDestructive);
        Assert.Equal("[ConfirmRemoveSet]", confirmation.ConfirmLabel);
        await confirmation.CancelCommand.ExecuteAsync();
        Assert.Null(active.Confirmation);
        _ = Assert.Single(Assert.Single((await SessionAsync(active)).Activities).Sets);

        await active.Selected!.Sets[0].RemoveCommand.ExecuteAsync();
        await active.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.Empty(Assert.Single((await SessionAsync(active)).Activities).Sets);
        Assert.Empty(active.Selected!.Sets);
    }

    [Fact]
    public async Task ActivitiesMoveUpAndDown()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat, TestWorkspace.Bench, TestWorkspace.PullUp);
        Assert.False(active.Activities[0].MoveUpCommand.CanExecute(parameter: null));
        Assert.False(active.Activities[2].MoveDownCommand.CanExecute(parameter: null));

        await active.Activities[2].MoveUpCommand.ExecuteAsync();

        Assert.Equal(["Back squat", "Pull-up", "Bench press"], active.Activities.Select(static activity => activity.Name), StringComparer.Ordinal);
        await active.Activities[0].MoveDownCommand.ExecuteAsync();
        Assert.Equal(["Pull-up", "Back squat", "Bench press"], active.Activities.Select(static activity => activity.Name), StringComparer.Ordinal);
        Assert.Equal(["Pull-up", "Back squat", "Bench press"], (await SessionAsync(active)).Activities.Select(static activity => activity.ExerciseName), StringComparer.Ordinal);
    }

    [Fact]
    public async Task AnActivityIsRemovedOnlyAfterANamedConfirmation()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat, TestWorkspace.Bench);

        await active.Activities[0].RemoveCommand.ExecuteAsync();
        Assert.Equal("[ConfirmRemoveActivity]", active.Confirmation!.ConfirmLabel);
        await active.Confirmation.ConfirmCommand.ExecuteAsync();

        Assert.Equal(["Bench press"], active.Activities.Select(static activity => activity.Name), StringComparer.Ordinal);
        Assert.Same(active.Activities[0], active.Selected);
        _ = Assert.Single((await SessionAsync(active)).Activities);
    }

    [Fact]
    public async Task APausedWorkoutShowsResumeAndDoesNotRecordASet()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);

        await active.PauseCommand.ExecuteAsync();

        Assert.True(active.IsPaused);
        Assert.False(active.CompleteSetCommand.CanExecute(parameter: null));
        Assert.True(active.ResumeCommand.CanExecute(parameter: null));
        Assert.False(active.PauseCommand.CanExecute(parameter: null));
        Assert.Equal(WorkoutSessionState.Paused, (await SessionAsync(active)).State);

        await active.ResumeCommand.ExecuteAsync();

        Assert.False(active.IsPaused);
        Assert.True(active.CompleteSetCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task TheElapsedTimeCountsOnlyActiveTime()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        _workspace.Clock.Advance(TimeSpan.FromMinutes(5));
        await active.PauseCommand.ExecuteAsync();
        _workspace.Clock.Advance(TimeSpan.FromMinutes(3));

        active.Tick();

        Assert.Equal("5:00", active.ElapsedText);
    }

    [Fact]
    public async Task FinishNeedsAConfirmationAndThenShowsTheSummary()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        Navigator navigator = _navigator!;

        await active.FinishCommand.ExecuteAsync();
        Confirmation confirmation = active.Confirmation!;
        Assert.False(confirmation.IsDestructive);
        Assert.Equal("[ConfirmFinish]", confirmation.ConfirmLabel);
        await confirmation.CancelCommand.ExecuteAsync();
        Assert.Equal(WorkoutSessionState.Active, (await SessionAsync(active)).State);

        await active.FinishCommand.ExecuteAsync();
        await active.Confirmation!.ConfirmCommand.ExecuteAsync();

        WorkoutDetailViewModel summary = Assert.IsType<WorkoutDetailViewModel>(navigator.Current);
        Assert.True(summary.IsSummary);
        Assert.Equal(active.SessionId, summary.SessionId);
        Assert.Equal(WorkoutSessionState.Completed, (await SessionAsync(active)).State);
    }

    [Fact]
    public async Task DiscardNeedsANamedConfirmationAndThenGoesToTrain()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        Navigator navigator = _navigator!;

        await active.DiscardCommand.ExecuteAsync();
        Assert.True(active.Confirmation!.IsDestructive);
        Assert.Equal("[ConfirmDiscard]", active.Confirmation.ConfirmLabel);
        await active.Confirmation.ConfirmCommand.ExecuteAsync();

        TrainViewModel home = Assert.IsType<TrainViewModel>(navigator.Current);
        Assert.False(home.HasOpenWorkout);
        Assert.Equal(WorkoutSessionState.Discarded, (await SessionAsync(active)).State);
    }

    [Fact]
    public async Task BackClosesAConfirmationOrThePickerBeforeItLeavesTheScreen()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        Navigator navigator = _navigator!;

        await active.DiscardCommand.ExecuteAsync();
        Assert.True(await navigator.GoBackAsync());
        Assert.Null(active.Confirmation);
        Assert.Same(active, navigator.Current);

        await active.OpenPickerCommand.ExecuteAsync();
        Assert.True(await navigator.GoBackAsync());
        Assert.False(active.IsPickerOpen);
        Assert.Same(active, navigator.Current);
        Assert.Equal(WorkoutSessionState.Active, (await SessionAsync(active)).State);
    }

    [Fact]
    public async Task AWorkoutFromARoutineFillsTheInputsFromTheTargets()
    {
        Guid routineId = Guid.NewGuid();
        Guid activityId = Guid.NewGuid();
        _ = await _workspace.Services.Routines.CreateAsync(routineId, "Legs", TestWorkspace.Cancel);
        _ = await _workspace.Services.Routines.AddActivityAsync(routineId, activityId, TestWorkspace.Squat, TestWorkspace.Cancel);
        Assert.True(Weight.TryFromKilograms(80m, out Weight? weight));
        Assert.True(Repetitions.TryFromCount(8, out Repetitions? reps));
        Assert.True(SetMeasurement.TryCreate(MeasurementForm.WeightAndReps, weight, reps, duration: null, out SetMeasurement? target));
        _ = await _workspace.Services.Routines.SetTargetsAsync(routineId, activityId, [target], TestWorkspace.Cancel);
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator));
        await navigator.ShowTabAsync(Tab.Train);

        await Assert.IsType<TrainViewModel>(navigator.Current).Routines[0].StartCommand.ExecuteAsync();

        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        Assert.Equal("80", active.Entry.WeightText);
        Assert.Equal("8", active.Entry.RepsText);
    }

    [Fact]
    public async Task EachActivityAndSetChangeStaysAfterARestart()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat, TestWorkspace.Bench, TestWorkspace.PullUp);
        await active.Activities[1].RemoveCommand.ExecuteAsync();
        await active.Confirmation!.ConfirmCommand.ExecuteAsync();
        await active.Activities[1].MoveUpCommand.ExecuteAsync();
        await active.Activities[1].SelectCommand.ExecuteAsync();
        await CompleteAsync(active, "100", "5");
        await CompleteAsync(active, "100", "3");
        await CompleteAsync(active, "100", "1");
        await active.Selected!.Sets[0].EditCommand.ExecuteAsync();
        active.Entry.WeightText = "110";
        await active.CompleteSetCommand.ExecuteAsync();
        await active.Selected.Sets[2].RemoveCommand.ExecuteAsync();
        await active.Confirmation!.ConfirmCommand.ExecuteAsync();

        _workspace.Restart();
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator));
        await Assert.IsType<TrainViewModel>(navigator.Current).ResumeCommand.ExecuteAsync();
        ActiveWorkoutViewModel resumed = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);

        Assert.Equal(["Pull-up", "Back squat"], resumed.Activities.Select(static activity => activity.Name), StringComparer.Ordinal);
        Assert.Equal(["110 kg × 5", "100 kg × 3"], resumed.Activities[1].Sets.Select(static set => set.Values), StringComparer.Ordinal);
    }

    [Fact]
    public async Task AfterARestartTheActivityOfTheLastLoggedSetIsSelected()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat, TestWorkspace.Bench, TestWorkspace.PullUp);
        await CompleteAsync(active, "100", "5");
        _workspace.Clock.Advance(TimeSpan.FromMinutes(2));
        await active.Activities[1].SelectCommand.ExecuteAsync();
        await CompleteAsync(active, "80", "8");
        _workspace.Clock.Advance(TimeSpan.FromMinutes(2));
        await active.Activities[0].SelectCommand.ExecuteAsync();

        ActiveWorkoutViewModel resumed = await ResumeAfterRestartAsync();

        Assert.Equal(active.Activities[1].ActivityId, resumed.Selected!.ActivityId);
        Assert.True(resumed.Activities[1].IsSelected);
        Assert.Equal("80", resumed.Entry.WeightText);
    }

    [Fact]
    public async Task AfterARestartTheFirstActivityIsSelectedWhenNothingIsLogged()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat, TestWorkspace.Bench);
        await active.Activities[1].SelectCommand.ExecuteAsync();

        ActiveWorkoutViewModel resumed = await ResumeAfterRestartAsync();

        Assert.Equal(active.Activities[0].ActivityId, resumed.Selected!.ActivityId);
    }

    [Fact]
    public async Task AfterARestartTheMostRecentlyStartedCardioIsSelected()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat);
        await CompleteAsync(active, "100", "5");
        _workspace.Clock.Advance(TimeSpan.FromMinutes(2));
        await active.AddCardioAsync(CardioType.Running);
        await active.StartCardioCommand.ExecuteAsync();
        _workspace.Clock.Advance(TimeSpan.FromMinutes(2));
        await active.Activities[0].SelectCommand.ExecuteAsync();

        ActiveWorkoutViewModel resumed = await ResumeAfterRestartAsync();

        Assert.True(resumed.IsCardioSelected);
        Assert.Equal(active.Activities[1].ActivityId, resumed.Selected!.ActivityId);
    }

    [Fact]
    public async Task AfterARemoveOfTheSelectedActivityTheFirstActivityIsSelected()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat, TestWorkspace.Bench, TestWorkspace.PullUp);
        await active.Activities[2].SelectCommand.ExecuteAsync();
        await CompleteAsync(active, "80", "8");
        await active.Activities[1].SelectCommand.ExecuteAsync();
        await active.Activities[1].RemoveCommand.ExecuteAsync();
        await active.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.Equal(active.Activities[0].ActivityId, active.Selected!.ActivityId);
    }

    [Fact]
    public async Task ARejectedValueErrorGoesWhenAnotherActivityIsSelected()
    {
        ActiveWorkoutViewModel active = await StartWithAsync(TestWorkspace.Squat, TestWorkspace.Bench);
        active.Entry.WeightText = "heavy";
        await active.CompleteSetCommand.ExecuteAsync();
        Assert.True(active.HasInputStatus);

        await active.Activities[1].SelectCommand.ExecuteAsync();

        Assert.False(active.HasInputStatus);
    }

    private async Task<ActiveWorkoutViewModel> ResumeAfterRestartAsync()
    {
        _workspace.Restart();
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        await Assert.IsType<TrainViewModel>(navigator.Current).ResumeCommand.ExecuteAsync().ConfigureAwait(false);
        return Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
    }

    private async Task<WorkoutSession> SessionAsync(ActiveWorkoutViewModel active)
    {
        return (await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel).ConfigureAwait(false))!;
    }

    private static async Task CompleteAsync(ActiveWorkoutViewModel active, string weight, string reps)
    {
        active.Entry.WeightText = weight;
        active.Entry.RepsText = reps;
        await active.CompleteSetCommand.ExecuteAsync().ConfigureAwait(false);
        Assert.False(active.HasStatus, active.Status);
    }

    private async Task<ActiveWorkoutViewModel> StartFreeAsync()
    {
        Navigator navigator = new();
        _navigator = navigator;
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        return Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
    }

    private async Task<ActiveWorkoutViewModel> StartWithAsync(params Guid[] exercises)
    {
        ActiveWorkoutViewModel active = await StartFreeAsync().ConfigureAwait(false);
        foreach (Guid exercise in exercises)
        {
            await active.AddExerciseAsync(exercise).ConfigureAwait(false);
        }

        await active.Activities[0].SelectCommand.ExecuteAsync().ConfigureAwait(false);
        return active;
    }
}

using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// R7 (UI): typed distance and resistance never get lost. Pause, Resume, Next, Finish, another activity from the sheet and
/// a new activity keep them, or save them first. A value that is not valid keeps the user on the block.
/// </summary>
public sealed class ActiveCardioValuesSafetyTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task NextOffersAnEarlierBlockThatIsNotDoneAndFinishShowsOnlyWhenNoneIsLeft()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.AddCardioAsync(CardioType.Running);
        await RunAndStopAsync(active);

        Assert.True(active.ShowsCardioNextStep);
        Assert.Equal("Next: " + active.Activities[0].Name, active.NextStepLabel);

        await active.NextStepCommand.ExecuteAsync();

        Assert.Same(active.Activities[0], active.Selected);
        await RunAndStopAsync(active);
        Assert.Equal("[Finish]", active.NextStepLabel);
    }

    [Fact]
    public async Task FinishFromTheSheetSavesTypedValuesFirst()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await RunAndStopAsync(active);
        active.Cardio.DistanceText = "3";

        await active.FinishCommand.ExecuteAsync();

        _ = Assert.IsType<Confirmation>(active.Confirmation);
        Assert.Equal(3000, (await SessionAsync(active)).Activities[0].Cardio!.Distance!.Metres);
    }

    [Fact]
    public async Task FinishFromTheSheetStaysOnTheBlockWhenAValueIsNotValid()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await RunAndStopAsync(active);
        active.Cardio.ResistanceText = "abc";

        await active.FinishCommand.ExecuteAsync();

        Assert.Null(active.Confirmation);
        Assert.Equal("[StatusInvalidCardio]", active.InputStatus);
        Assert.Equal("abc", active.Cardio.ResistanceText);
    }

    [Fact]
    public async Task PauseAndResumeKeepTypedValuesAndNextSavesThem()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await active.StartCardioCommand.ExecuteAsync();
        active.Cardio.DistanceText = "5.2";
        active.Cardio.ResistanceText = "7";

        await active.PauseCommand.ExecuteAsync();
        await active.ResumeCommand.ExecuteAsync();

        Assert.Equal(("5.2", "7"), (active.Cardio.DistanceText, active.Cardio.ResistanceText));
        await active.StopCardioCommand.ExecuteAsync();
        await active.NextStepCommand.ExecuteAsync();
        Assert.Equal("Bench press", active.Selected!.Name);
        CardioEntry entry = (await SessionAsync(active)).Activities[0].Cardio!;
        Assert.Equal((5200, 7), (entry.Distance!.Metres, entry.Resistance!.Level));
    }

    [Fact]
    public async Task WhilePausedNextAsksToResumeToSaveTheCardioValuesAndKeepsThem()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await RunAndStopAsync(active);
        active.Cardio.DistanceText = "5.2";
        await active.PauseCommand.ExecuteAsync();

        await active.NextStepCommand.ExecuteAsync();

        Assert.Equal("[StatusPausedCardio]", active.Status);
        Assert.Equal("5.2", active.Cardio.DistanceText);
        Assert.True(active.IsCardioSelected);
        await active.ResumeCommand.ExecuteAsync();
        await active.NextStepCommand.ExecuteAsync();
        Assert.Equal("Bench press", active.Selected!.Name);
        Assert.Equal(5200, (await SessionAsync(active)).Activities[0].Cardio!.Distance!.Metres);
    }

    [Fact]
    public async Task PauseAndResumeKeepAnInvalidValueAndNextStaysOnTheBlock()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await active.StartCardioCommand.ExecuteAsync();
        active.Cardio.DistanceText = "abc";

        await active.PauseCommand.ExecuteAsync();
        await active.ResumeCommand.ExecuteAsync();
        await active.StopCardioCommand.ExecuteAsync();

        Assert.Equal("abc", active.Cardio.DistanceText);
        await active.NextStepCommand.ExecuteAsync();
        Assert.True(active.IsCardioSelected);
        Assert.Equal("[StatusInvalidCardio]", active.InputStatus);
        Assert.Equal("abc", active.Cardio.DistanceText);
    }

    [Fact]
    public async Task AnInvalidResistanceWithALaterActivityKeepsTheBlockSelectedAndStoresNothing()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await RunAndStopAsync(active);
        ActivityItem block = active.Selected!;
        active.Cardio.DistanceText = "5";
        active.Cardio.ResistanceText = "-3";

        await active.NextStepCommand.ExecuteAsync();

        Assert.Equal(block.ActivityId, active.Selected!.ActivityId);
        Assert.Equal("[StatusInvalidCardio]", active.InputStatus);
        CardioEntry entry = (await SessionAsync(active)).Activities[0].Cardio!;
        Assert.Null(entry.Distance);
        Assert.Null(entry.Resistance);
    }

    [Fact]
    public async Task AnotherActivityFromTheSheetSavesTypedValuesFirst()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await active.StartCardioCommand.ExecuteAsync();
        active.Cardio.DistanceText = "2.5";

        await active.Activities[1].SelectCommand.ExecuteAsync();

        Assert.Equal("Bench press", active.Selected!.Name);
        Assert.Equal(2500, (await SessionAsync(active)).Activities[0].Cardio!.Distance!.Metres);
    }

    [Fact]
    public async Task AnotherActivityFromTheSheetStaysOnTheBlockWhenAValueIsNotValid()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await active.StartCardioCommand.ExecuteAsync();
        active.Cardio.DistanceText = "abc";

        await active.Activities[1].SelectCommand.ExecuteAsync();

        Assert.True(active.IsCardioSelected);
        Assert.Equal("[StatusInvalidCardio]", active.InputStatus);
        Assert.Equal("abc", active.Cardio.DistanceText);
        Assert.Null((await SessionAsync(active)).Activities[0].Cardio!.Distance);
    }

    [Fact]
    public async Task AddingAnExerciseSavesTypedValuesFirst()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.StartCardioCommand.ExecuteAsync();
        active.Cardio.DistanceText = "4";

        await active.AddExerciseAsync(TestWorkspace.Bench);

        Assert.Equal("Bench press", active.Selected!.Name);
        Assert.Equal(4000, (await SessionAsync(active)).Activities[0].Cardio!.Distance!.Metres);
    }

    [Fact]
    public async Task ASaveStillShowsTheStoredValueInTheInput()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.StartCardioCommand.ExecuteAsync();
        active.Cardio.DistanceText = "5.20";

        await active.SaveCardioCommand.ExecuteAsync();

        Assert.Equal("5.2", active.Cardio.DistanceText);
        Assert.False(active.Cardio.HasPendingValues);
    }

    [Fact]
    public async Task ChangingOnlyTheResistanceThenNextKeepsTheStoredDistanceThatTheInputRounded()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await StoreDistanceAsync(active, metres: 5234);
        await RunAndStopAsync(active);
        Assert.Equal("5.23", active.Cardio.DistanceText);

        active.Cardio.ResistanceText = "8";
        await active.NextStepCommand.ExecuteAsync();

        Assert.Equal("Bench press", active.Selected!.Name);
        CardioEntry entry = (await SessionAsync(active)).Activities[0].Cardio!;
        Assert.Equal((5234, 8), (entry.Distance!.Metres, entry.Resistance!.Level));
    }

    [Fact]
    public async Task ChangingOnlyTheResistanceThenSaveKeepsTheStoredDistanceAndChangingOnlyTheDistanceKeepsTheResistance()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await StoreDistanceAsync(active, metres: 5234);
        active.Cardio.ResistanceText = "8";

        await active.SaveCardioCommand.ExecuteAsync();

        CardioEntry entry = (await SessionAsync(active)).Activities[0].Cardio!;
        Assert.Equal((5234, 8), (entry.Distance!.Metres, entry.Resistance!.Level));
        active.Cardio.DistanceText = "6";

        await active.SaveCardioCommand.ExecuteAsync();

        entry = (await SessionAsync(active)).Activities[0].Cardio!;
        Assert.Equal((6000, 8), (entry.Distance!.Metres, entry.Resistance!.Level));
    }

    [Fact]
    public async Task ChangingOnlyTheResistanceThenFinishKeepsTheStoredDistance()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await StoreDistanceAsync(active, metres: 5234);
        await RunAndStopAsync(active);
        active.Cardio.ResistanceText = "8";

        await active.FinishCommand.ExecuteAsync();

        Assert.Equal(5234, (await SessionAsync(active)).Activities[0].Cardio!.Distance!.Metres);
    }

    [Fact]
    public async Task AFailedReloadAfterASaveDoesNotBringBackTheOldValuesAndALaterResistanceEditKeepsTheSavedDistance()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await RunAndStopAsync(active);
        active.Cardio.DistanceText = "5.2";
        _workspace.Sessions.FailFind = true;

        await active.SaveCardioCommand.ExecuteAsync();

        Assert.Equal("5.2", active.Cardio.DistanceText);
        _workspace.Sessions.FailFind = false;
        active.Cardio.ResistanceText = "8";
        await active.NextStepCommand.ExecuteAsync();

        Assert.Equal("Bench press", active.Selected!.Name);
        CardioEntry entry = (await SessionAsync(active)).Activities[0].Cardio!;
        Assert.Equal((5200, 8), (entry.Distance!.Metres, entry.Resistance!.Level));
    }

    [Fact]
    public async Task AFailedReloadAfterASaveStillCountsTheSavedValuesAsTheBaselineSoClearingThemIsSaved()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await RunAndStopAsync(active);
        active.Cardio.DistanceText = "5.2";
        _workspace.Sessions.FailFind = true;
        await active.SaveCardioCommand.ExecuteAsync();
        Assert.False(active.Cardio.HasPendingValues);
        Assert.Contains("5.2", active.Cardio.DistanceShown, StringComparison.Ordinal);
        Assert.Equal("[CardioValuesSummary]", active.Cardio.ValuesSummary);
        _workspace.Sessions.FailFind = false;

        active.Cardio.DistanceText = string.Empty;
        Assert.True(active.Cardio.HasPendingValues);
        await active.NextStepCommand.ExecuteAsync();

        Assert.Equal("Bench press", active.Selected!.Name);
        Assert.Null((await SessionAsync(active)).Activities[0].Cardio!.Distance);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task WhileASaveWritesTheActionsAreOffBackIsConsumedAndTheyComeBackAfterwardsAlsoAfterAFailure(bool fails)
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await RunAndStopAsync(active);
        active.Cardio.DistanceText = "5.2";
        TaskCompletionSource gate = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.UpdateGate = gate.Task;

        Task saving = active.SaveCardioCommand.ExecuteAsync();

        Assert.True(active.IsWriting);
        Assert.True(active.HasOverlay);
        Assert.True(active.TryCloseOverlay());
        Assert.False(active.SaveCardioCommand.CanExecute(parameter: null));
        Assert.False(active.NextStepCommand.CanExecute(parameter: null));
        Assert.False(active.FinishCommand.CanExecute(parameter: null));
        Assert.False(active.Activities[1].SelectCommand.CanExecute(parameter: null));
        _workspace.Sessions.FailUpdates = fails;
        gate.SetResult();
        await saving.ConfigureAwait(true);

        Assert.False(active.IsWriting);
        Assert.True(active.SaveCardioCommand.CanExecute(parameter: null));
        Assert.True(active.NextStepCommand.CanExecute(parameter: null));
        Assert.True(active.FinishCommand.CanExecute(parameter: null));
        Assert.True(active.Activities[1].SelectCommand.CanExecute(parameter: null));
        Assert.Equal("5.2", active.Cardio.DistanceText);
        Assert.Equal(fails ? null : 5200, (await SessionAsync(active)).Activities[0].Cardio!.Distance?.Metres);
    }

    private async Task StoreDistanceAsync(ActiveWorkoutViewModel active, int metres)
    {
        Assert.True(Distance.TryFromMetres(metres, out Distance? distance));
        Guid activityId = active.Activities[0].ActivityId;
        _ = await _workspace.Services.Sessions.RecordCardioAsync(active.SessionId, activityId, distance, resistance: null, TestWorkspace.Cancel).ConfigureAwait(false);
        await active.Activities[0].SelectCommand.ExecuteAsync().ConfigureAwait(false);
    }

    private static async Task RunAndStopAsync(ActiveWorkoutViewModel active)
    {
        await active.StartCardioCommand.ExecuteAsync().ConfigureAwait(false);
        await active.StopCardioCommand.ExecuteAsync().ConfigureAwait(false);
    }

    private async Task<ActiveWorkoutViewModel> StartCardioAsync()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddCardioAsync(CardioType.IndoorCycling).ConfigureAwait(false);
        return active;
    }

    private async Task<WorkoutSession> SessionAsync(ActiveWorkoutViewModel active)
    {
        return (await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel).ConfigureAwait(false))!;
    }
}

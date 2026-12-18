using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// R7 (UI): the cardio layout of the active workout. The distance and the resistance are collapsed while the block
/// runs and open after Stop. After Stop, the primary action leads on: Next, or Finish workout when nothing is left to log.
/// </summary>
public sealed class ActiveCardioActionTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task BeforeStartAndWhileRunningTheActionIsStartAndStopAndNoNextShows()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        Assert.True(active.Cardio.IsNotStarted);
        Assert.False(active.ShowsCardioNextStep);
        Assert.False(active.NextStepCommand.CanExecute(parameter: null));

        await active.StartCardioCommand.ExecuteAsync();

        Assert.True(active.Cardio.IsRunning);
        Assert.False(active.ShowsCardioNextStep);
        Assert.False(active.NextStepCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task AfterStopWithAnActivityLeftTheActionIsNextAndItNamesTheActivity()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await RunAndStopAsync(active);

        Assert.True(active.ShowsCardioNextStep);
        Assert.Equal("Next: Bench press", active.NextStepLabel);
        Assert.True(active.NextStepCommand.CanExecute(parameter: null));

        await active.NextStepCommand.ExecuteAsync();

        Assert.Equal("Bench press", active.Selected!.Name);
        Assert.False(active.ShowsCardioNextStep);
    }

    [Fact]
    public async Task AfterStopOnTheLastActivityTheActionIsFinishWorkoutAndItAsksLikeTheSheet()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await RunAndStopAsync(active);

        Assert.True(active.ShowsCardioNextStep);
        Assert.Equal("[Finish]", active.NextStepLabel);

        await active.NextStepCommand.ExecuteAsync();

        Confirmation question = Assert.IsType<Confirmation>(active.Confirmation);
        Assert.False(question.IsDestructive);
        await question.CancelCommand.ExecuteAsync();
        await active.FinishCommand.ExecuteAsync();
        Confirmation sheet = Assert.IsType<Confirmation>(active.Confirmation);
        Assert.Equal((sheet.Title, sheet.Message, sheet.ConfirmLabel), (question.Title, question.Message, question.ConfirmLabel));
    }

    [Fact]
    public async Task AStrengthExerciseNeverMakesFinishTheActionAfterACardioStop()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await RunAndStopAsync(active);
        Assert.Equal("Next: Bench press", active.NextStepLabel);

        await active.NextStepCommand.ExecuteAsync();

        Assert.True(active.IsStrengthSelected);
        Assert.False(active.ShowsCardioNextStep);
        Assert.False(active.Cardio.IsNotStarted);
        Assert.True(active.CompleteSetCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task NextSkipsALaterCardioBlockThatIsDoneAndFinishShowsWhenOnlyDoneBlocksFollow()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.AddCardioAsync(CardioType.Running);
        await RunAndStopAsync(active);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await RunAndStopAsync(active);

        Assert.Equal("[Finish]", active.NextStepLabel);

        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();

        Assert.Equal("Next: Bench press", active.NextStepLabel);
        await active.NextStepCommand.ExecuteAsync();
        Assert.Equal("Bench press", active.Selected!.Name);
    }

    [Fact]
    public async Task TypedValuesAreSavedBeforeNextLeavesTheBlock()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.AddExerciseAsync(TestWorkspace.Bench);
        await active.Activities[0].SelectCommand.ExecuteAsync();
        await RunAndStopAsync(active);
        active.Cardio.DistanceText = "5.2";
        active.Cardio.ResistanceText = "7";
        Assert.True(active.Cardio.HasPendingValues);

        await active.NextStepCommand.ExecuteAsync();

        Assert.Equal("Bench press", active.Selected!.Name);
        CardioEntry entry = (await SessionAsync(active)).Activities[0].Cardio!;
        Assert.Equal(5200, entry.Distance!.Metres);
        Assert.Equal(7, entry.Resistance!.Level);
    }

    [Fact]
    public async Task AnInvalidTypedValueKeepsTheUserOnTheBlockAndNeitherNextNorFinishRuns()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await RunAndStopAsync(active);
        active.Cardio.DistanceText = "abc";

        await active.NextStepCommand.ExecuteAsync();

        Assert.Null(active.Confirmation);
        Assert.True(active.IsCardioSelected);
        Assert.Equal("[StatusInvalidCardio]", active.InputStatus);
        Assert.Equal("abc", active.Cardio.DistanceText);
    }

    [Fact]
    public async Task TypedValuesAreSavedBeforeFinishAsks()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await RunAndStopAsync(active);
        active.Cardio.DistanceText = "3";

        await active.NextStepCommand.ExecuteAsync();

        _ = Assert.IsType<Confirmation>(active.Confirmation);
        Assert.Equal(3000, (await SessionAsync(active)).Activities[0].Cardio!.Distance!.Metres);
    }

    [Fact]
    public async Task TheValuesAreCollapsedBeforeStartAndWhileRunningAndOpenAfterStop()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        Assert.False(active.Cardio.IsValuesExpanded);
        Assert.True(active.Cardio.ShowsValuesToggle);

        await active.StartCardioCommand.ExecuteAsync();
        Assert.False(active.Cardio.IsValuesExpanded);
        Assert.True(active.Cardio.ShowsValuesToggle);

        await active.StopCardioCommand.ExecuteAsync();
        Assert.True(active.Cardio.IsValuesExpanded);
        Assert.False(active.Cardio.ShowsValuesToggle);
    }

    [Fact]
    public async Task ATapOnTheRowOpensAndClosesTheValuesAndTheNameSaysWhichState()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.StartCardioCommand.ExecuteAsync();
        string collapsed = active.Cardio.ValuesToggleName;

        active.Cardio.IsValuesOpen = true;

        Assert.True(active.Cardio.IsValuesExpanded);
        Assert.False(string.Equals(collapsed, active.Cardio.ValuesToggleName, StringComparison.Ordinal));
        active.Cardio.IsValuesOpen = false;
        Assert.False(active.Cardio.IsValuesExpanded);
        Assert.Equal(collapsed, active.Cardio.ValuesToggleName);
    }

    [Fact]
    public async Task TheZoneStripStaysHiddenOnCardioWhileTheHeaderKeepsTheTimeAndTheHeartRate()
    {
        ActiveWorkoutViewModel active = await StartCardioAsync();
        await active.StartCardioCommand.ExecuteAsync();
        active.Tick();

        Assert.False(active.ShowsZoneStrip);
        Assert.False(string.IsNullOrEmpty(active.ElapsedText));
        Assert.False(string.IsNullOrEmpty(active.HeartRate.ValueText));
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

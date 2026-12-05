using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-007 (full flow) and AC-058: Finish shows a summary in the display unit, Done goes Home, and History opens a
/// read-only detail. Back from the detail returns to the same History row.
/// </summary>
public sealed class WorkoutDetailTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task FinishShowsASummaryWithTheDurationActivitiesAndSetsInTheDisplayUnit()
    {
        await _workspace.Services.Settings.SetDisplayUnitsAsync(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Miles), TestWorkspace.Cancel);
        ActiveWorkoutViewModel active = await StartFreeAsync();
        await active.AddExerciseAsync(TestWorkspace.Squat);
        active.Entry.WeightText = "225";
        active.Entry.RepsText = "5";
        await active.CompleteSetCommand.ExecuteAsync();
        _workspace.Clock.Advance(TimeSpan.FromMinutes(3));
        await active.CompleteSetCommand.ExecuteAsync();
        _workspace.Clock.Advance(TimeSpan.FromMinutes(17));

        WorkoutDetailViewModel summary = await FinishAsync(active);

        Assert.True(summary.IsSummary);
        Assert.Equal("20:00", summary.DurationText);
        Assert.Equal("[SessionSize]", summary.SizeText);
        DetailActivity squat = Assert.Single(summary.Activities);
        Assert.Equal("Back squat", squat.Name);
        Assert.Equal(["225 lb × 5", "225 lb × 5"], squat.Lines.Select(static line => line.Value), StringComparer.Ordinal);
        Assert.Equal(["Set 1", "Set 2"], squat.Lines.Select(static line => line.Label), StringComparer.Ordinal);
    }

    [Fact]
    public async Task ACardioBlockInTheSummaryShowsAbsentValuesAndNoHeartRateNumber()
    {
        ActiveWorkoutViewModel active = await StartFreeAsync();
        await active.AddCardioAsync(CardioType.Walking);
        await active.StartCardioCommand.ExecuteAsync();
        _workspace.Clock.Advance(TimeSpan.FromMinutes(25));
        active.Cardio.DistanceText = "2.5";
        await active.SaveCardioCommand.ExecuteAsync();

        WorkoutDetailViewModel summary = await FinishAsync(active);

        DetailActivity walk = Assert.Single(summary.Activities);
        Assert.Equal("[CardioWalking]", walk.Name);
        Assert.Equal(
            [("[DetailTime]", "25:00"), ("[DetailDistance]", "2.5 km"), ("[DetailResistance]", "Not recorded"), ("[DetailHeartRate]", "[HeartRateUnavailable]")],
            walk.Lines.Select(static line => (line.Label, line.Value)));
    }

    [Fact]
    public async Task DoneGoesHomeWithNoOpenWorkout()
    {
        ActiveWorkoutViewModel active = await StartFreeAsync();
        await active.AddExerciseAsync(TestWorkspace.Squat);
        WorkoutDetailViewModel summary = await FinishAsync(active);

        await summary.DoneCommand.ExecuteAsync();

        HomeViewModel home = Assert.IsType<HomeViewModel>(_navigator.Current);
        Assert.False(home.HasOpenWorkout);
        Assert.False(await _navigator.GoBackAsync());
    }

    [Fact]
    public async Task HistoryOpensTheReadOnlyDetailOfAWorkout()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        HistoryViewModel history = await ShowHistoryAsync();

        await history.Workouts.Single().OpenCommand.ExecuteAsync();

        WorkoutDetailViewModel detail = Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
        Assert.False(detail.IsSummary);
        Assert.Equal(sessionId, detail.SessionId);
        Assert.Equal("4:00", detail.DurationText);
        Assert.Equal(["100 kg × 5", "100 kg × 5"], Assert.Single(detail.Activities).Lines.Select(static line => line.Value), StringComparer.Ordinal);
        Assert.Equal(WorkoutSessionState.Completed, (await _workspace.Services.Sessions.FindAsync(sessionId, TestWorkspace.Cancel))!.State);
    }

    [Fact]
    public async Task BackFromTheDetailReturnsToTheSameHistoryRow()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        Guid second = await _workspace.FinishedWorkoutAsync(sets: 3);
        HistoryViewModel history = await ShowHistoryAsync();
        await history.Workouts.Single(item => item.SessionId == second).OpenCommand.ExecuteAsync();

        WorkoutDetailViewModel detail = Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
        await detail.BackCommand.ExecuteAsync();

        Assert.Same(history, _navigator.Current);
        HistoryItem target = Assert.IsType<HistoryItem>(history.FocusTarget);
        Assert.Equal(second, target.SessionId);
        Assert.Contains(target, history.Workouts);
    }

    private async Task<ActiveWorkoutViewModel> StartFreeAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await Assert.IsType<HomeViewModel>(_navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        return Assert.IsType<ActiveWorkoutViewModel>(_navigator.Current);
    }

    private async Task<HistoryViewModel> ShowHistoryAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowTabAsync(Tab.History).ConfigureAwait(false);
        return Assert.IsType<HistoryViewModel>(_navigator.Current);
    }

    private async Task<WorkoutDetailViewModel> FinishAsync(ActiveWorkoutViewModel active)
    {
        await active.FinishCommand.ExecuteAsync().ConfigureAwait(false);
        await active.Confirmation!.ConfirmCommand.ExecuteAsync().ConfigureAwait(false);
        return Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
    }
}

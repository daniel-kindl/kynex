using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// R2 (full flow): Finish shows a complete summary in the display unit, Done goes
/// Train, and History opens a read-only detail. Back from the detail returns to the same History row.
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
        Assert.False(summary.HasNotes);
        Assert.Equal(
            [("[DetailDate]", "12/5/2026"), ("[DetailStart]", "18:00"), ("[DetailEnd]", "18:20"), ("[DetailPaused]", "0:00"), ("[DetailExercises]", "1"), ("[DetailSets]", "2")],
            summary.Overview.Select(static line => (line.Label, line.Value)));
    }

    [Fact]
    public async Task TheDetailShowsTheDateTheTimesThePausedTimeAndTheNotes()
    {
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel)).Session!.Id;
        _workspace.Clock.Advance(TimeSpan.FromMinutes(20));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.PauseAsync(sessionId, TestWorkspace.Cancel)).Outcome);
        _workspace.Clock.Advance(TimeSpan.FromMinutes(5));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.ResumeAsync(sessionId, TestWorkspace.Cancel)).Outcome);
        _workspace.Clock.Advance(TimeSpan.FromMinutes(15));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel)).Outcome);
        await _workspace.WhenSettledAsync();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.Corrections.ReplaceNotesAsync(sessionId, "Felt strong", TestWorkspace.Cancel)).Outcome);
        HistoryViewModel history = await ShowHistoryAsync();

        await history.Workouts().Single().OpenCommand.ExecuteAsync();

        WorkoutDetailViewModel detail = Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
        Assert.Equal("Saturday, December 5, 2026", detail.TitleText);
        Assert.Equal("35:00", detail.DurationText);
        Assert.Equal(
            [("[DetailStart]", "18:00"), ("[DetailEnd]", "18:40"), ("[DetailPaused]", "5:00"), ("[DetailExercises]", "0"), ("[DetailSets]", "0")],
            detail.Overview.Select(static line => (line.Label, line.Value)));
        Assert.True(detail.HasNotes);
        Assert.Equal("Felt strong", detail.NotesText);
    }

    [Fact]
    public async Task TheDetailOfAWorkoutAcrossMidnightShowsTheEndOnTheNextDay()
    {
        _workspace.Clock.Advance(TimeSpan.FromMinutes(330));
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel)).Session!.Id;
        _workspace.Clock.Advance(TimeSpan.FromMinutes(70));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel)).Outcome);
        await _workspace.WhenSettledAsync();
        HistoryViewModel history = await ShowHistoryAsync();

        await history.Workouts().Single().OpenCommand.ExecuteAsync();

        WorkoutDetailViewModel detail = Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
        Assert.Equal(
            [("[DetailStart]", "23:30"), ("[DetailEnd]", "00:40 (next day)"), ("[DetailPaused]", "0:00"), ("[DetailExercises]", "0"), ("[DetailSets]", "0")],
            detail.Overview.Select(static line => (line.Label, line.Value)));
        Assert.False(detail.HasNotes);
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
            [
                ("[DetailTime]", "25:00"),
                ("[DetailDistance]", "2.5 km"),
                ("[DetailResistance]", "Not recorded"),
                ("[DetailTypedAverageHeartRate]", "Not recorded"),
                ("[DetailTypedPeakHeartRate]", "Not recorded"),
            ],
            walk.Lines.Select(static line => (line.Label, line.Value)));
    }

    [Fact]
    public async Task DoneGoesToTrainWithNoOpenWorkout()
    {
        ActiveWorkoutViewModel active = await StartFreeAsync();
        await active.AddExerciseAsync(TestWorkspace.Squat);
        WorkoutDetailViewModel summary = await FinishAsync(active);

        await summary.DoneCommand.ExecuteAsync();

        TrainViewModel home = Assert.IsType<TrainViewModel>(_navigator.Current);
        Assert.False(home.HasOpenWorkout);
        Assert.False(await _navigator.GoBackAsync());
    }

    [Fact]
    public async Task HistoryOpensTheDetailOfAWorkout()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        HistoryViewModel history = await ShowHistoryAsync();

        await history.Workouts().Single().OpenCommand.ExecuteAsync();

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
        await history.Workouts().Single(item => item.SessionId == second).OpenCommand.ExecuteAsync();

        WorkoutDetailViewModel detail = Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
        await detail.BackCommand.ExecuteAsync();

        Assert.Same(history, _navigator.Current);
        HistoryItem target = Assert.IsType<HistoryItem>(history.FocusTarget);
        Assert.Equal(second, target.SessionId);
        Assert.Contains(target, history.Workouts());
    }

    [Fact]
    public async Task BackFromTheDetailWithNoChangeKeepsTheHistoryRows()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 1);
        HistoryViewModel history = await ShowHistoryAsync();
        IReadOnlyList<object> rows = history.Rows;
        await history.Workouts().Single(item => item.SessionId == sessionId).OpenCommand.ExecuteAsync();

        await Assert.IsType<WorkoutDetailViewModel>(_navigator.Current).BackCommand.ExecuteAsync();

        Assert.Same(rows, history.Rows);
    }

    [Fact]
    public async Task BackFromTheDetailAfterAZoneChangeShowsTheNewDate()
    {
        // A workout that the store kept without an offset shows in the zone of the device, so a zone change can move it.
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 1);
        StoreFile.ClearOffsets(_workspace.StorePath);

        HistoryViewModel history = await ShowHistoryAsync();
        Assert.Equal(_workspace.Context(_navigator).Formatter.LongDate(new DateOnly(2026, 12, 5)), history.Rows.OfType<HistoryHeading>().Single().Text);
        await history.Workouts().Single(item => item.SessionId == sessionId).OpenCommand.ExecuteAsync();

        _workspace.Clock.Zone = TimeZoneInfo.CreateCustomTimeZone("Test/Plus8", TimeSpan.FromHours(8), "Plus 8", "Plus 8");
        await Assert.IsType<WorkoutDetailViewModel>(_navigator.Current).BackCommand.ExecuteAsync();

        Assert.Equal(_workspace.Context(_navigator).Formatter.LongDate(new DateOnly(2026, 12, 6)), history.Rows.OfType<HistoryHeading>().Single().Text);
        Assert.Equal(_workspace.Context(_navigator).Formatter.Date(new DateOnly(2026, 12, 6)), history.Workouts().Single().Date);
    }

    private async Task<ActiveWorkoutViewModel> StartFreeAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await Assert.IsType<TrainViewModel>(_navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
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

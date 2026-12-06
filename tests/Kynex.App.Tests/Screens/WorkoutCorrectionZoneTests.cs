using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-024 and invariant 11 for a typed time correction. The correction reads the typed date and times in the zone of
/// the device when the device is in the zone of the workout, so a new date takes its own UTC offset and the daylight
/// saving changes follow a defined rule. In another zone, the correction reads them in the stored offset. A value that
/// the user did not change keeps its instant, also its seconds.
/// </summary>
public sealed class WorkoutCorrectionZoneTests : IDisposable
{
    private static readonly TimeSpan s_winter = TimeSpan.FromHours(1);
    private static readonly TimeSpan s_summer = TimeSpan.FromHours(2);

    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task AMovedDateTakesTheOffsetOfTheZoneOnThatDate()
    {
        _workspace.Clock.Zone = TestZones.Bratislava;
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();
        Assert.Equal("19:00", correction.StartText);

        WorkoutSession stored = await SaveAsync(correction, sessionId, "7/1/2026", "19:00", "19:30");

        Assert.Equal(new DateTimeOffset(2026, 7, 1, 17, 0, 0, TimeSpan.Zero), stored.StartedAt);
        Assert.Equal(new DateTimeOffset(2026, 7, 1, 17, 30, 0, TimeSpan.Zero), stored.EndedAt);
        Assert.Equal(s_summer, stored.UtcOffset);
        Assert.Equal(("7/1/2026", "19:00", "19:30"), (correction.DateText, correction.StartText, correction.EndText));
    }

    [Fact]
    public async Task ATimeThatTheSpringChangeSkipsMovesLaterByTheSkippedHour()
    {
        _workspace.Clock.Zone = TestZones.Bratislava;
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();

        WorkoutSession stored = await SaveAsync(correction, sessionId, "3/29/2026", "02:30", "04:00");

        Assert.Equal(new DateTimeOffset(2026, 3, 29, 1, 30, 0, TimeSpan.Zero), stored.StartedAt);
        Assert.Equal(new DateTimeOffset(2026, 3, 29, 2, 0, 0, TimeSpan.Zero), stored.EndedAt);
        Assert.Equal(s_summer, stored.UtcOffset);
        Assert.Equal(("03:30", "04:00"), (correction.StartText, correction.EndText));
    }

    [Fact]
    public async Task ATimeThatTheAutumnChangeShowsTwiceIsTheFirstOfTheTwo()
    {
        _workspace.Clock.Zone = TestZones.Bratislava;
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();

        WorkoutSession stored = await SaveAsync(correction, sessionId, "10/25/2026", "02:30", "03:30");

        Assert.Equal(new DateTimeOffset(2026, 10, 25, 0, 30, 0, TimeSpan.Zero), stored.StartedAt);
        Assert.Equal(new DateTimeOffset(2026, 10, 25, 2, 30, 0, TimeSpan.Zero), stored.EndedAt);
        Assert.Equal(s_summer, stored.UtcOffset);
        Assert.Equal(TimeSpan.FromHours(2), stored.GetActiveDuration(DateTimeOffset.MaxValue));
    }

    [Fact]
    public async Task AStartThatTheUserDidNotChangeKeepsItsInstantInTheSecondCopyOfTheRepeatedHour()
    {
        _workspace.Clock.Zone = TestZones.Bratislava;
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        DateTimeOffset secondCopy = new DateTimeOffset(2026, 10, 25, 1, 30, 0, TimeSpan.Zero).ToOffset(s_winter);
        Assert.Equal(SessionCommandOutcome.Applied, (await _workspace.Services.Sessions.Corrections.MoveTimesAsync(sessionId, secondCopy, secondCopy.AddMinutes(30), TestWorkspace.Cancel)).Outcome);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();
        Assert.Equal(("10/25/2026", "02:30", "03:00"), (correction.DateText, correction.StartText, correction.EndText));

        correction.EndText = "03:10";
        await correction.SaveTimesCommand.ExecuteAsync();

        Assert.Null(correction.Status);
        WorkoutSession stored = (await _workspace.Services.Sessions.FindAsync(sessionId, TestWorkspace.Cancel))!;
        Assert.Equal(3, stored.Revision);
        Assert.Equal(new DateTimeOffset(2026, 10, 25, 1, 30, 0, TimeSpan.Zero), stored.StartedAt);
        Assert.Equal(new DateTimeOffset(2026, 10, 25, 2, 10, 0, TimeSpan.Zero), stored.EndedAt);
        Assert.Equal(s_winter, stored.UtcOffset);
        Assert.Equal(TimeSpan.FromMinutes(40), stored.GetActiveDuration(DateTimeOffset.MaxValue));
    }

    [Fact]
    public async Task AWorkoutAcrossMidnightAndTheAutumnChangeKeepsTheTypedClockTimes()
    {
        _workspace.Clock.Zone = TestZones.Bratislava;
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();

        WorkoutSession stored = await SaveAsync(correction, sessionId, "10/24/2026", "23:30", "03:30");

        Assert.Equal(new DateTimeOffset(2026, 10, 24, 21, 30, 0, TimeSpan.Zero), stored.StartedAt);
        Assert.Equal(new DateTimeOffset(2026, 10, 25, 2, 30, 0, TimeSpan.Zero), stored.EndedAt);
        Assert.Equal(s_summer, stored.UtcOffset);
        Assert.Equal(("10/24/2026", "23:30", "03:30"), (correction.DateText, correction.StartText, correction.EndText));
        WorkoutDetailViewModel detail = await BackToDetailAsync();
        Assert.Contains(detail.Overview, static line => string.Equals(line.Value, "03:30 (next day)", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AfterAZoneChangeATypedTimeIsReadInTheOffsetOfTheWorkout()
    {
        _workspace.Clock.Zone = TestZones.Bratislava;
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        _workspace.Clock.Zone = TestZones.FixedMinusFive;
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();
        Assert.Equal("19:00", correction.StartText);

        WorkoutSession stored = await SaveAsync(correction, sessionId, "12/4/2026", "07:00", "07:30");

        Assert.Equal(new DateTimeOffset(2026, 12, 4, 6, 0, 0, TimeSpan.Zero), stored.StartedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 4, 6, 30, 0, TimeSpan.Zero), stored.EndedAt);
        Assert.Equal(s_winter, stored.UtcOffset);
        Assert.Equal(("07:00", "07:30"), (correction.StartText, correction.EndText));
    }

    [Fact]
    public async Task ADateOnlyChangeKeepsTheSecondsOfTheStartAndTheEnd()
    {
        _workspace.Clock.Advance(TimeSpan.FromSeconds(45));
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 2);
        WorkoutCorrectionViewModel correction = await OpenCorrectionAsync();
        Assert.Equal(("18:00", "18:04"), (correction.StartText, correction.EndText));

        WorkoutSession stored = await SaveAsync(correction, sessionId, "12/4/2026", "18:00", "18:04");

        Assert.Equal(new DateTimeOffset(2026, 12, 4, 18, 0, 45, TimeSpan.Zero), stored.StartedAt);
        Assert.Equal(new DateTimeOffset(2026, 12, 4, 18, 4, 45, TimeSpan.Zero), stored.EndedAt);
        Assert.Equal(TimeSpan.FromMinutes(4), stored.GetActiveDuration(DateTimeOffset.MaxValue));
    }

    private async Task<WorkoutSession> SaveAsync(WorkoutCorrectionViewModel correction, Guid sessionId, string date, string start, string end)
    {
        correction.DateText = date;
        correction.StartText = start;
        correction.EndText = end;
        await correction.SaveTimesCommand.ExecuteAsync().ConfigureAwait(false);
        Assert.Null(correction.Status);
        WorkoutSession stored = (await _workspace.Services.Sessions.FindAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false))!;
        Assert.Equal(2, stored.Revision);
        return stored;
    }

    private async Task<WorkoutDetailViewModel> BackToDetailAsync()
    {
        Assert.True(await _navigator.GoBackAsync().ConfigureAwait(false));
        return Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
    }

    private async Task<WorkoutCorrectionViewModel> OpenCorrectionAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowTabAsync(Tab.History).ConfigureAwait(false);
        await Assert.IsType<HistoryViewModel>(_navigator.Current).Workouts()[0].OpenCommand.ExecuteAsync().ConfigureAwait(false);
        WorkoutDetailViewModel detail = Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
        await detail.EditCommand.ExecuteAsync().ConfigureAwait(false);
        return Assert.IsType<WorkoutCorrectionViewModel>(_navigator.Current);
    }
}

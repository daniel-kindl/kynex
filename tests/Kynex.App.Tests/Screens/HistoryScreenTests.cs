using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// (`UI`) History shows the workouts by local date. Several workouts on one day, a workout across midnight and
/// a later time zone change show consistent dates and times.
/// </summary>
public sealed class HistoryScreenTests : IDisposable
{
    private static readonly CultureInfo s_english = CultureInfo.GetCultureInfo("en-US");

    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task HistoryShowsOneHeadingForEachLocalDateWithTheNewestWorkoutFirst()
    {
        Guid first = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromHours(2));
        Guid second = await _workspace.FinishedWorkoutAsync(sets: 2);
        _workspace.Clock.Advance(TimeSpan.FromDays(1));
        Guid next = await _workspace.FinishedWorkoutAsync(sets: 1);

        HistoryViewModel history = await ShowHistoryAsync();

        Assert.Equal([Heading(2026, 12, 6), Heading(2026, 12, 5)], history.Days().Select(static day => day.Heading), StringComparer.Ordinal);
        Assert.Equal([next], history.Days()[0].Workouts.Select(static item => item.SessionId));
        Assert.Equal([second, first], history.Days()[1].Workouts.Select(static item => item.SessionId));
        Assert.Equal([next, second, first], history.Workouts().Select(static item => item.SessionId));
        Assert.Same(history.Days()[1].Workouts[0], history.Workouts()[1]);
        Assert.Equal("20:02 to 20:06", history.Days()[1].Workouts[0].Times);
    }

    [Fact]
    public async Task TheRowsAreEachDateHeadingThenItsWorkoutsInTheOrderThatTheyShow()
    {
        Guid first = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromHours(2));
        Guid second = await _workspace.FinishedWorkoutAsync(sets: 2);
        _workspace.Clock.Advance(TimeSpan.FromDays(1));
        Guid next = await _workspace.FinishedWorkoutAsync(sets: 1);

        HistoryViewModel history = await ShowHistoryAsync();

        Assert.Equal(
            [(Heading(2026, 12, 6), true), next, (Heading(2026, 12, 5), false), second, first],
            history.Rows.Select(static row => row switch
            {
                HistoryItem item => item.SessionId,
                HistoryHeading heading => (heading.Text, heading.IsFirst),
                _ => row,
            }));
        Assert.Same(history.Days()[1].Workouts[0], history.Rows[3]);
    }

    [Fact]
    public async Task AWorkoutAcrossMidnightIsOnTheDateOfItsStartAndEndsOnTheNextDay()
    {
        _workspace.Clock.Advance(TimeSpan.FromMinutes(330));
        Guid late = await FinishedAsync(TimeSpan.FromMinutes(70));

        HistoryViewModel history = await ShowHistoryAsync();

        HistoryDayRows day = Assert.Single(history.Days());
        Assert.Equal(Heading(2026, 12, 5), day.Heading);
        HistoryItem item = Assert.Single(day.Workouts);
        Assert.Equal(late, item.SessionId);
        Assert.Equal("23:30 to 00:40 (next day)", item.Times);
        Assert.Equal("1:10:00", item.Duration);
    }

    [Fact]
    public async Task AWorkoutKeepsItsDateAndTimesWhenTheDeviceIsLaterInAnotherZone()
    {
        _workspace.Clock.Zone = TimeZoneInfo.CreateCustomTimeZone("Test/Prague", TimeSpan.FromHours(1), "Prague", "Prague");
        _workspace.Clock.Advance(TimeSpan.FromMinutes(330));
        _ = await FinishedAsync(TimeSpan.FromMinutes(40));
        _workspace.Clock.Zone = TimeZoneInfo.Utc;

        HistoryViewModel history = await ShowHistoryAsync();

        HistoryDayRows day = Assert.Single(history.Days());
        Assert.Equal(Heading(2026, 12, 6), day.Heading);
        Assert.Equal("00:30 to 01:10", Assert.Single(day.Workouts).Times);
    }

    [Fact]
    public async Task AnEmptyHistoryHasNoDate()
    {
        HistoryViewModel history = await ShowHistoryAsync();

        Assert.True(history.IsEmpty);
        Assert.Empty(history.Days());
        Assert.Empty(history.Rows);
    }

    private static string Heading(int year, int month, int day)
    {
        return new DateOnly(year, month, day).ToString("D", s_english);
    }

    [Fact]
    public async Task EachRowNamesTheActivitiesOfItsWorkoutInOrder()
    {
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel)).Session!.Id;
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, Guid.NewGuid(), TestWorkspace.Squat, TestWorkspace.Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddCardioActivityAsync(sessionId, Guid.NewGuid(), CardioType.Running, TestWorkspace.Cancel)).Outcome);
        _workspace.Clock.Advance(TimeSpan.FromMinutes(30));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel)).Outcome);
        await _workspace.WhenSettledAsync();
        _workspace.Clock.Advance(TimeSpan.FromHours(1));
        _ = await FinishedAsync(TimeSpan.FromMinutes(10));

        HistoryViewModel history = await ShowHistoryAsync();

        Assert.Equal(["[HistoryNoExercises]", "Back squat[NameSeparator][CardioRunning]"], history.Workouts().Select(static item => item.Names), StringComparer.Ordinal);
    }

    private async Task<Guid> FinishedAsync(TimeSpan duration)
    {
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(false)).Session!.Id;
        _workspace.Clock.Advance(duration);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        await _workspace.WhenSettledAsync().ConfigureAwait(false);
        return sessionId;
    }

    private async Task<HistoryViewModel> ShowHistoryAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowTabAsync(Tab.History).ConfigureAwait(false);
        return Assert.IsType<HistoryViewModel>(_navigator.Current);
    }
}

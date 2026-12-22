using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>R11: History shows the workouts of a month in a calendar. A tap on a day shows the workouts of that day.</summary>
public sealed class HistoryCalendarTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task HistoryOpensAsAListAndOffersTheCalendarOnlyWithAWorkout()
    {
        HistoryViewModel empty = await ShowHistoryAsync();
        Assert.False(empty.HasWorkouts);
        Assert.Null(empty.Calendar);

        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        HistoryViewModel history = await ShowHistoryAsync();

        Assert.Null(history.Calendar);
        Assert.Equal([("[HistoryList]", true), ("[HistoryCalendar]", false)], history.Views.Select(static view => (view.Name, view.IsSelected)));

        await history.Views[1].SelectCommand.ExecuteAsync();
        Assert.NotNull(history.Calendar);
        Assert.Equal([false, true], history.Views.Select(static view => view.IsSelected));

        await history.Views[0].SelectCommand.ExecuteAsync();
        Assert.Null(history.Calendar);
        Assert.Equal([true, false], history.Views.Select(static view => view.IsSelected));
    }

    [Fact]
    public async Task TheCalendarOpensOnTheMonthOfTodayWithTheLatestWorkoutDaySelected()
    {
        // 5 December 2026 is a Saturday, so 1 December is a Tuesday, the second column of a week from Monday.
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromDays(16));
        Guid latest = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromDays(1));

        HistoryCalendar calendar = await ShowCalendarAsync();

        Assert.Equal("December 2026", calendar.MonthText);
        Assert.Equal(1, calendar.FirstColumn);
        Assert.Equal(Enumerable.Range(1, 31).Select(static day => new DateOnly(2026, 12, day)), calendar.Days.Select(static day => day.Date));
        Assert.Equal([5, 21], WorkoutDays(calendar));
        Assert.Equal(Enumerable.Range(23, 9), calendar.Days.Where(static day => day.IsFuture).Select(static day => day.Date.Day));
        Assert.Equal([21], SelectedDays(calendar));
        Assert.Equal("Monday, December 21, 2026", calendar.SelectedDate);
        Assert.Equal([latest], calendar.Workouts.Select(static item => item.SessionId));
    }

    [Fact]
    public async Task ATapOnADayShowsItsWorkoutsWithTheNewestFirst()
    {
        Guid first = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromHours(2));
        Guid second = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromDays(3));
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        HistoryCalendar calendar = await ShowCalendarAsync();
        Assert.Equal([8], SelectedDays(calendar));

        await calendar.Days[4].SelectCommand.ExecuteAsync();

        Assert.Equal([5], SelectedDays(calendar));
        Assert.Equal("Saturday, December 5, 2026", calendar.SelectedDate);
        Assert.Equal([second, first], calendar.Workouts.Select(static item => item.SessionId));

        // A second tap on the day keeps it selected.
        await calendar.Days[4].SelectCommand.ExecuteAsync();
        Assert.Equal([5], SelectedDays(calendar));
    }

    [Fact]
    public async Task TheMonthsGoFromTheFirstWorkoutToTodayAcrossNewYear()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromDays(60));
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);

        HistoryCalendar calendar = await ShowCalendarAsync();

        // 1 February 2027 is a Monday, and 1 January 2027 is a Friday.
        Assert.Equal(("February 2027", 0, 28), Month(calendar));
        Assert.Equal([3], SelectedDays(calendar));
        Assert.False(calendar.NextCommand.CanExecute(parameter: null));

        await calendar.PreviousCommand.ExecuteAsync();
        Assert.Equal(("January 2027", 4, 31), Month(calendar));
        Assert.Empty(WorkoutDays(calendar));
        Assert.Empty(SelectedDays(calendar));
        Assert.Empty(calendar.Workouts);
        Assert.False(calendar.HasSelection);

        await calendar.PreviousCommand.ExecuteAsync();
        Assert.Equal(("December 2026", 1, 31), Month(calendar));
        Assert.Equal([5], SelectedDays(calendar));
        Assert.True(calendar.HasSelection);
        Assert.False(calendar.PreviousCommand.CanExecute(parameter: null));

        await calendar.NextCommand.ExecuteAsync();
        Assert.Equal("January 2027", calendar.MonthText);
    }

    [Fact]
    public async Task AWorkoutAfterTodayStaysInReach()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.MoveWallClock(TimeSpan.FromDays(-30));

        HistoryCalendar calendar = await ShowCalendarAsync();

        Assert.Equal("November 2026", calendar.MonthText);
        await calendar.NextCommand.ExecuteAsync();
        Assert.Equal([5], SelectedDays(calendar));
        Assert.False(calendar.NextCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task AWorkoutIsOnTheLocalDateOfItsStartAlsoInAnotherZone()
    {
        // The start is 23:30 UTC on 5 December, and 00:30 on 6 December in the zone of the workout.
        _workspace.Clock.Zone = TimeZoneInfo.CreateCustomTimeZone("Test/Prague", TimeSpan.FromHours(1), "Prague", "Prague");
        _workspace.Clock.Advance(TimeSpan.FromMinutes(330));
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Zone = TimeZoneInfo.Utc;

        Assert.Equal([6], WorkoutDays(await ShowCalendarAsync()));
    }

    [Fact]
    public async Task TheCalendarKeepsItsMonthAndItsDayAfterADeleteOnTheDetail()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromDays(3));
        Guid kept = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromHours(1));
        Guid deleted = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromDays(40));
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        HistoryCalendar calendar = await ShowCalendarAsync();
        await calendar.PreviousCommand.ExecuteAsync();
        Assert.Equal([8], SelectedDays(calendar));

        await DeleteAndGoBackAsync(calendar, deleted);

        calendar = ShownCalendar();
        Assert.Equal("December 2026", calendar.MonthText);
        Assert.Equal([8], SelectedDays(calendar));
        Assert.Equal([kept], calendar.Workouts.Select(static item => item.SessionId));

        // The day has no workout left, so the latest day of the month with a workout shows.
        await DeleteAndGoBackAsync(calendar, kept);

        calendar = ShownCalendar();
        Assert.Equal("December 2026", calendar.MonthText);
        Assert.Equal([5], WorkoutDays(calendar));
        Assert.Equal([5], SelectedDays(calendar));
    }

    [Fact]
    public async Task HistoryIsAnEmptyListAfterTheDeleteOfTheLastWorkout()
    {
        Guid only = await _workspace.FinishedWorkoutAsync(sets: 1);

        await DeleteAndGoBackAsync(await ShowCalendarAsync(), only);

        HistoryViewModel history = Assert.IsType<HistoryViewModel>(_navigator.Current);
        Assert.True(history.IsEmpty);
        Assert.Null(history.Calendar);
    }

    private static (string Name, int FirstColumn, int Days) Month(HistoryCalendar calendar)
    {
        return (calendar.MonthText, calendar.FirstColumn, calendar.Days.Count);
    }

    private static IEnumerable<int> WorkoutDays(HistoryCalendar calendar)
    {
        return calendar.Days.Where(static day => day.HasWorkouts).Select(static day => day.Date.Day);
    }

    private static IEnumerable<int> SelectedDays(HistoryCalendar calendar)
    {
        return calendar.Days.Where(static day => day.IsSelected).Select(static day => day.Date.Day);
    }

    private async Task DeleteAndGoBackAsync(HistoryCalendar calendar, Guid sessionId)
    {
        await calendar.Workouts.Single(item => item.SessionId == sessionId).OpenCommand.ExecuteAsync().ConfigureAwait(false);
        _ = Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
        Assert.Equal(SessionCommandOutcome.Applied, (await _workspace.Services.Sessions.DeleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        Assert.True(await _navigator.GoBackAsync().ConfigureAwait(false));
    }

    private HistoryCalendar ShownCalendar()
    {
        return Assert.IsType<HistoryCalendar>(Assert.IsType<HistoryViewModel>(_navigator.Current).Calendar);
    }

    private async Task<HistoryCalendar> ShowCalendarAsync()
    {
        await (await ShowHistoryAsync().ConfigureAwait(false)).Views[1].SelectCommand.ExecuteAsync().ConfigureAwait(false);
        return ShownCalendar();
    }

    private async Task<HistoryViewModel> ShowHistoryAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowTabAsync(Tab.History).ConfigureAwait(false);
        return Assert.IsType<HistoryViewModel>(_navigator.Current);
    }
}

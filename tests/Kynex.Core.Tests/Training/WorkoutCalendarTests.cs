using System;
using System.Linq;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

/// <summary>
/// invariant 11: History places each workout on the local date of its start, in the UTC offset of its start.
/// Several workouts on one day, a workout across midnight and a later time zone change give consistent dates.
/// </summary>
public sealed class WorkoutCalendarTests
{
    private static readonly TimeSpan s_prague = TimeSpan.FromHours(1);
    private static readonly TimeSpan s_newYork = TimeSpan.FromHours(-5);
    private static readonly TimeZoneInfo s_newYorkZone = TimeZoneInfo.CreateCustomTimeZone("Test/NewYork", s_newYork, "New York", "New York");

    [Fact]
    public void TwoWorkoutsOnOneDayAreOneDateWithTheNewestFirst()
    {
        WorkoutSession morning = Completed(new DateTimeOffset(2026, 12, 5, 7, 0, 0, s_prague), TimeSpan.FromMinutes(45));
        WorkoutSession evening = Completed(new DateTimeOffset(2026, 12, 5, 18, 0, 0, s_prague), TimeSpan.FromMinutes(60));
        WorkoutSession yesterday = Completed(new DateTimeOffset(2026, 12, 4, 18, 0, 0, s_prague), TimeSpan.FromMinutes(60));

        WorkoutDay[] days = [.. WorkoutCalendar.Group(Summaries(morning, yesterday, evening), TimeZoneInfo.Utc)];

        Assert.Equal([new DateOnly(2026, 12, 5), new DateOnly(2026, 12, 4)], days.Select(static day => day.Date));
        Assert.Equal([evening.Id, morning.Id], days[0].Workouts.Select(static workout => workout.Id));
        Assert.Equal([yesterday.Id], days[1].Workouts.Select(static workout => workout.Id));
    }

    [Fact]
    public void AWorkoutAcrossMidnightIsOnTheDateOfItsStart()
    {
        WorkoutSession late = Completed(new DateTimeOffset(2026, 12, 5, 23, 30, 0, s_prague), TimeSpan.FromMinutes(70));

        WorkoutDay day = Assert.Single(WorkoutCalendar.Group(Summaries(late), TimeZoneInfo.Utc));

        Assert.Equal(new DateOnly(2026, 12, 5), day.Date);
        Assert.Equal(new DateTimeOffset(2026, 12, 5, 23, 30, 0, s_prague), WorkoutCalendar.LocalStart(late, TimeZoneInfo.Utc));
        DateTimeOffset end = WorkoutCalendar.LocalEnd(late, TimeZoneInfo.Utc)!.Value;
        Assert.Equal(new DateTime(2026, 12, 6, 0, 40, 0), end.DateTime);
        Assert.Equal(s_prague, end.Offset);
    }

    [Fact]
    public void AWorkoutKeepsItsDateAndTimeWhenTheDeviceIsLaterInAnotherZone()
    {
        WorkoutSession afterMidnight = Completed(new DateTimeOffset(2026, 12, 6, 0, 30, 0, s_prague), TimeSpan.FromMinutes(40));

        WorkoutDay day = Assert.Single(WorkoutCalendar.Group(Summaries(afterMidnight), s_newYorkZone));

        Assert.Equal(new DateOnly(2026, 12, 6), day.Date);
        Assert.Equal(new DateTime(2026, 12, 6, 0, 30, 0), WorkoutCalendar.LocalStart(afterMidnight, s_newYorkZone)!.Value.DateTime);
    }

    [Fact]
    public void DatesSortByTheLocalDateBeforeTheStartInstant()
    {
        // Prague 01:00 on 6 December is 00:00 UTC. New York 20:00 on 5 December is 01:00 UTC, one hour later.
        WorkoutSession prague = Completed(new DateTimeOffset(2026, 12, 6, 1, 0, 0, s_prague), TimeSpan.FromMinutes(30));
        WorkoutSession newYork = Completed(new DateTimeOffset(2026, 12, 5, 20, 0, 0, s_newYork), TimeSpan.FromMinutes(30));

        WorkoutDay[] days = [.. WorkoutCalendar.Group(Summaries(newYork, prague), TimeZoneInfo.Utc)];

        Assert.Equal([new DateOnly(2026, 12, 6), new DateOnly(2026, 12, 5)], days.Select(static day => day.Date));
        Assert.Equal(prague.Id, Assert.Single(days[0].Workouts).Id);
        Assert.Equal(newYork.Id, Assert.Single(days[1].Workouts).Id);
    }

    [Fact]
    public void AWorkoutWithNoStoredOffsetUsesTheFallbackZone()
    {
        DateTimeOffset start = new(2026, 12, 6, 2, 0, 0, TimeSpan.Zero);
        WorkoutSession stored = WorkoutSession.Restore(
            Guid.NewGuid(), WorkoutSessionState.Completed, [new ActivePeriod(start, start.AddMinutes(30))], [], rest: null, SessionMetadata.Initial);

        WorkoutDay day = Assert.Single(WorkoutCalendar.Group(Summaries(stored), s_newYorkZone));

        Assert.Equal(new DateOnly(2026, 12, 5), day.Date);
        Assert.Equal(new DateTime(2026, 12, 5, 21, 0, 0), WorkoutCalendar.LocalStart(stored, s_newYorkZone)!.Value.DateTime);
    }

    [Fact]
    public void ADraftHasNoLocalStartOrEnd()
    {
        WorkoutSession draft = WorkoutSession.CreateDraft(Guid.NewGuid());

        Assert.Null(WorkoutCalendar.LocalStart(draft, TimeZoneInfo.Utc));
        Assert.Null(WorkoutCalendar.LocalEnd(draft, TimeZoneInfo.Utc));
    }

    [Fact]
    public void ACompletedWorkoutHasAnEndAndAPausedTime()
    {
        DateTimeOffset start = new(2026, 12, 5, 18, 0, 0, s_prague);
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.Start(start));
        Assert.Equal(SessionChange.Applied, session.Pause(start.AddMinutes(20)));
        Assert.Null(session.EndedAt);
        Assert.Equal(TimeSpan.FromMinutes(3), session.GetPausedDuration(start.AddMinutes(23)));
        Assert.Equal(SessionChange.Applied, session.Resume(start.AddMinutes(25)));
        Assert.Equal(SessionChange.Applied, session.Complete(start.AddMinutes(40)));

        Assert.Equal(start, session.StartedAt);
        Assert.Equal(start.AddMinutes(40), session.EndedAt);
        Assert.Equal(TimeSpan.FromMinutes(5), session.GetPausedDuration(DateTimeOffset.MaxValue));
        Assert.Equal(TimeSpan.Zero, WorkoutSession.CreateDraft(Guid.NewGuid()).GetPausedDuration(start));
    }

    [Fact]
    public void ASummaryShowsInTheSameZoneAsItsWorkout()
    {
        DateTimeOffset start = new(2026, 12, 6, 0, 30, 0, s_prague);
        WorkoutSession stored = WorkoutSession.Restore(
            Guid.NewGuid(), WorkoutSessionState.Completed, [new ActivePeriod(start, start.AddMinutes(70))], [], rest: null, new SessionMetadata(1, Notes: null, s_prague));
        WorkoutSummary summary = WorkoutSummary.Of(stored);

        foreach (TimeZoneInfo device in new[] { TimeZoneInfo.Utc, s_newYorkZone })
        {
            Assert.Equal(WorkoutCalendar.LocalStart(stored, device), WorkoutCalendar.LocalStart(summary, device));
            Assert.Equal(WorkoutCalendar.LocalEnd(stored, device), WorkoutCalendar.LocalEnd(summary, device));
            Assert.Equal(WorkoutCalendar.LocalStart(stored, device)!.Value.Offset, WorkoutCalendar.LocalStart(summary, device).Offset);
        }
    }

    [Theory]
    [InlineData(-60)]
    [InlineData(60)]
    public void AStoredOffsetAtTheEdgeOfTheCalendarGivesTheZoneResult(int offsetMinutes)
    {
        // A restored workout can start at the first or last instant that DateTimeOffset holds. The stored offset then
        // moves the local start out of range, and the zone conversion keeps it at the edge.
        TimeSpan offset = TimeSpan.FromMinutes(offsetMinutes);
        DateTimeOffset start = offsetMinutes < 0 ? new DateTimeOffset(1, 1, 1, 0, 30, 0, TimeSpan.Zero) : new DateTimeOffset(9999, 12, 31, 23, 30, 0, TimeSpan.Zero);
        WorkoutSummary edge = new(Guid.CreateVersion7(), start, start, TimeSpan.Zero, offset, ActivityCount: 0, SetCount: 0, []);
        TimeZoneInfo stored = TimeZoneInfo.CreateCustomTimeZone("Test/Stored", offset, "Stored", "Stored");

        Assert.Equal(TimeZoneInfo.ConvertTime(start, stored), WorkoutCalendar.LocalStart(edge, s_newYorkZone));
    }

    private static WorkoutSummary[] Summaries(params WorkoutSession[] sessions)
    {
        return Array.ConvertAll(sessions, WorkoutSummary.Of);
    }

    private static WorkoutSession Completed(DateTimeOffset start, TimeSpan duration)
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.CreateVersion7(start));
        Assert.Equal(SessionChange.Applied, session.Start(start));
        Assert.Equal(SessionChange.Applied, session.Complete(start + duration));
        return session;
    }
}

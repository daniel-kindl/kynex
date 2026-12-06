using System;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

/// <summary>
/// AC-024 and invariant 11 at the daylight saving changes: a workout shows in the zone of the device when the device is
/// in the zone of the workout, else in its stored offset. A typed local time is read in that zone with a defined rule
/// for the hour that the clock skips and the hour that the clock shows twice.
/// </summary>
public sealed class WorkoutZoneTests
{
    private static readonly TimeSpan s_winter = TimeSpan.FromHours(1);
    private static readonly TimeSpan s_summer = TimeSpan.FromHours(2);

    [Fact]
    public void AWorkoutShowsInTheZoneOfTheDeviceWhenTheDeviceGaveItsOffset()
    {
        WorkoutSession december = Completed(new DateTimeOffset(2026, 12, 5, 19, 0, 0, s_winter), TimeSpan.FromMinutes(30));

        Assert.Same(TestZones.Bratislava, WorkoutCalendar.ZoneOf(december, TestZones.Bratislava));
    }

    [Fact]
    public void AWorkoutShowsInItsStoredOffsetWhenTheDeviceIsInAnotherZone()
    {
        WorkoutSession december = Completed(new DateTimeOffset(2026, 12, 5, 19, 0, 0, s_winter), TimeSpan.FromMinutes(30));

        TimeZoneInfo zone = WorkoutCalendar.ZoneOf(december, TestZones.FixedMinusFive);

        Assert.Equal(s_winter, zone.GetUtcOffset(new DateTime(2026, 7, 1, 12, 0, 0, DateTimeKind.Unspecified)));
        Assert.Equal(s_winter, zone.GetUtcOffset(new DateTime(2026, 12, 5, 12, 0, 0, DateTimeKind.Unspecified)));
    }

    [Fact]
    public void AWorkoutWithNoStoredOffsetShowsInTheZoneOfTheDeviceOnItsDate()
    {
        DateTimeOffset start = new(2026, 7, 1, 17, 0, 0, TimeSpan.Zero);
        WorkoutSession stored = WorkoutSession.Restore(
            Guid.NewGuid(), WorkoutSessionState.Completed, [new ActivePeriod(start, start.AddMinutes(30))], [], rest: null, SessionMetadata.Initial);

        DateTimeOffset local = WorkoutCalendar.LocalStart(stored, TestZones.Bratislava)!.Value;

        Assert.Same(TestZones.Bratislava, WorkoutCalendar.ZoneOf(stored, TestZones.Bratislava));
        Assert.Equal(new DateTime(2026, 7, 1, 19, 0, 0), local.DateTime);
        Assert.Equal(s_summer, local.Offset);
    }

    [Fact]
    public void TheEndOfAWorkoutAcrossTheAutumnChangeShowsTheClockTimeAfterTheChange()
    {
        // 23:30 on 24 October is in summer time. The clock goes back at 03:00, so 03:30 on 25 October is in winter time.
        WorkoutSession night = Completed(new DateTimeOffset(2026, 10, 24, 23, 30, 0, s_summer), TimeSpan.FromHours(5));

        DateTimeOffset end = WorkoutCalendar.LocalEnd(night, TestZones.Bratislava)!.Value;

        Assert.Equal(new DateTime(2026, 10, 25, 3, 30, 0), end.DateTime);
        Assert.Equal(s_winter, end.Offset);
        Assert.Equal(new DateTime(2026, 10, 24, 23, 30, 0), WorkoutCalendar.LocalStart(night, TestZones.Bratislava)!.Value.DateTime);
    }

    [Fact]
    public void AResolvedTimeTakesTheOffsetOfItsDate()
    {
        Assert.Equal(new DateTimeOffset(2026, 7, 1, 19, 0, 0, s_summer), WorkoutCalendar.Resolve(new DateTime(2026, 7, 1, 19, 0, 0), TestZones.Bratislava));
        Assert.Equal(new DateTimeOffset(2026, 12, 1, 19, 0, 0, s_winter), WorkoutCalendar.Resolve(new DateTime(2026, 12, 1, 19, 0, 0), TestZones.Bratislava));
    }

    [Fact]
    public void ATimeThatTheSpringChangeSkipsMovesLaterByTheSkippedHour()
    {
        // On 29 March the clock goes from 02:00 to 03:00, so 02:30 does not exist. It becomes 03:30 summer time.
        DateTimeOffset resolved = WorkoutCalendar.Resolve(new DateTime(2026, 3, 29, 2, 30, 0), TestZones.Bratislava);

        Assert.Equal(new DateTimeOffset(2026, 3, 29, 3, 30, 0, s_summer), resolved);
        Assert.Equal(new DateTimeOffset(2026, 3, 29, 1, 30, 0, TimeSpan.Zero), resolved.ToUniversalTime());
    }

    [Fact]
    public void ATimeThatTheAutumnChangeShowsTwiceIsTheFirstOfTheTwo()
    {
        // On 25 October the clock goes from 03:00 back to 02:00, so 02:30 shows twice. The first is in summer time.
        DateTimeOffset resolved = WorkoutCalendar.Resolve(new DateTime(2026, 10, 25, 2, 30, 0), TestZones.Bratislava);

        Assert.Equal(new DateTimeOffset(2026, 10, 25, 2, 30, 0, s_summer), resolved);
        Assert.Equal(new DateTimeOffset(2026, 10, 25, 0, 30, 0, TimeSpan.Zero), resolved.ToUniversalTime());
    }

    private static WorkoutSession Completed(DateTimeOffset start, TimeSpan duration)
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.CreateVersion7(start));
        Assert.Equal(SessionChange.Applied, session.Start(start));
        Assert.Equal(SessionChange.Applied, session.Complete(start + duration));
        return session;
    }
}

using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Schedule;
using Xunit;

namespace Kynex.Infrastructure.Tests.Schedule;

/// <summary>
/// AC-023: the reminder check sets one alarm for the next reminder, shows each due reminder once, and follows the schedule,
/// the clock and the time zone.
/// </summary>
public sealed class ReminderCoordinatorTests : IDisposable
{
    private readonly ReminderHarness _harness = new();

    public void Dispose()
    {
        _harness.Dispose();
    }

    [Fact]
    public async Task TheRemindersAreOffByDefaultAndACheckSetsNoAlarm()
    {
        (_, ReminderCoordinator reminders) = _harness.Process();

        await reminders.CheckAsync(ReminderTrigger.Launch, Cancel);

        Assert.Null(_harness.Scheduler.Alarm);
        Assert.Empty(_harness.Scheduler.Requests);
        Assert.Empty(_harness.Notifier.Shown);
        Assert.Equal([(ReminderTrigger.Launch, ReminderScheduleOutcome.None)], _harness.Listener.Scheduled);
    }

    [Fact]
    public async Task TurningTheRemindersOnSetsTheAlarmForTheNextReminderWithNoAlert()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();

        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(19, 0));
        await reminders.WhenIdleAsync(Cancel);

        ReminderOccurrence alarm = Assert.IsType<ReminderOccurrence>(_harness.Scheduler.Alarm);
        Assert.Equal((new DateOnly(2026, 12, 5), new DateTimeOffset(2026, 12, 5, 19, 0, 0, TimeSpan.Zero), "Legs"), (alarm.Date, alarm.Due, alarm.RoutineName));
        Assert.Equal((ReminderTrigger.Edited, ReminderScheduleOutcome.Exact), _harness.Listener.Scheduled[^1]);
        Assert.Empty(_harness.Notifier.Shown);
    }

    [Fact]
    public async Task AnEditAfterTheReminderTimeDoesNotAlertForTheTimeThatPassed()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _harness.Clock.Advance(TimeSpan.FromMinutes(5));

        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        await reminders.WhenIdleAsync(Cancel);

        Assert.Empty(_harness.Notifier.Shown);
        Assert.Equal(new DateOnly(2026, 12, 12), _harness.Scheduler.Alarm!.Date);
        Assert.Contains(ReminderDecisionKind.AlreadyPast, _harness.Listener.Decisions);
        Assert.DoesNotContain(ReminderDecisionKind.TooLate, _harness.Listener.Decisions);
    }

    [Fact]
    public async Task MovingTheAssignmentToTodayAfterItsTimeDoesNotAlertForTheTimeThatPassed()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        Guid id = await _harness.ArrangeAsync(schedule, DayOfWeek.Monday, new TimeOnly(18, 0));
        await reminders.WhenIdleAsync(Cancel);
        _harness.Clock.Advance(TimeSpan.FromMinutes(10));

        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.MoveAsync(id, DayOfWeek.Saturday, Cancel));
        await reminders.WhenIdleAsync(Cancel);
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        Assert.Empty(_harness.Notifier.Shown);
        Assert.Equal(new DateOnly(2026, 12, 12), _harness.Scheduler.Alarm!.Date);
        Assert.Equal([ReminderDecisionKind.AlreadyPast], _harness.Listener.Decisions);
    }

    [Fact]
    public async Task TakingBackASkipAfterTheTimeDoesNotAlertForTheTimeThatPassed()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        Guid id = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.SkipAsync(id, new DateOnly(2026, 12, 5), Cancel));
        await reminders.WhenIdleAsync(Cancel);
        _harness.Clock.Advance(TimeSpan.FromMinutes(10));

        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.UnskipAsync(id, new DateOnly(2026, 12, 5), Cancel));
        await reminders.WhenIdleAsync(Cancel);
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        Assert.Empty(_harness.Notifier.Shown);
        Assert.Equal([ReminderDecisionKind.AlreadyPast], _harness.Listener.Decisions);
    }

    [Fact]
    public async Task AnEditOfAnotherAssignmentKeepsTheReminderThatIsPendingTodayAndTheAlarmShowsIt()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        Guid other = await _harness.ArrangeAsync(schedule, DayOfWeek.Monday, new TimeOnly(7, 30), "Pull day");
        await reminders.WhenIdleAsync(Cancel);
        _harness.Clock.Advance(TimeSpan.FromMinutes(7));

        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.SetReminderTimeAsync(other, new TimeOnly(8, 0), Cancel));
        await reminders.WhenIdleAsync(Cancel);

        Assert.Equal((new DateOnly(2026, 12, 5), "Legs"), (_harness.Scheduler.Alarm!.Date, _harness.Scheduler.Alarm.RoutineName));
        Assert.Empty(_harness.Notifier.Shown);
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);
        Assert.Equal("Legs", Assert.Single(_harness.Notifier.Shown).RoutineName);
        Assert.Equal(new DateOnly(2026, 12, 7), _harness.Scheduler.Alarm!.Date);
    }

    [Fact]
    public async Task ALaunchWhileTheReminderIsPendingKeepsTodaysAlarmAndTheAlarmShowsIt()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        await reminders.WhenIdleAsync(Cancel);
        _harness.Clock.Advance(TimeSpan.FromMinutes(7));

        await reminders.CheckAsync(ReminderTrigger.Launch, Cancel);

        Assert.Equal(new DateOnly(2026, 12, 5), _harness.Scheduler.Alarm!.Date);
        Assert.Empty(_harness.Notifier.Shown);
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);
        Assert.Equal(new DateOnly(2026, 12, 5), Assert.Single(_harness.Notifier.Shown).Date);
        Assert.Equal(new DateOnly(2026, 12, 12), _harness.Scheduler.Alarm!.Date);
    }

    [Fact]
    public async Task AReminderThatCameTooLateIsDroppedOnceAndTheDropIsStoredAndReported()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        await reminders.WhenIdleAsync(Cancel);
        _harness.Clock.Advance(TimeSpan.FromMinutes(100));

        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        Assert.Empty(_harness.Notifier.Shown);
        Assert.Equal([ReminderDecisionKind.TooLate], _harness.Listener.Decisions);
        Assert.Equal(1, _harness.Database.Scalar("SELECT count(*) FROM reminder_decision WHERE outcome = 'too-late'"));
        Assert.Equal(new DateOnly(2026, 12, 12), _harness.Scheduler.Alarm!.Date);
    }

    [Fact]
    public async Task ALaunchLongAfterTheTimeDropsTheLostReminderAndSetsTheAlarmForNextWeek()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        await reminders.WhenIdleAsync(Cancel);
        _harness.Clock.Advance(TimeSpan.FromHours(3));

        await reminders.CheckAsync(ReminderTrigger.Launch, Cancel);

        Assert.Empty(_harness.Notifier.Shown);
        Assert.Equal([ReminderDecisionKind.TooLate], _harness.Listener.Decisions);
        Assert.Equal(new DateOnly(2026, 12, 12), _harness.Scheduler.Alarm!.Date);
    }

    [Fact]
    public async Task TheAlarmShowsTheReminderOnceAndSetsTheAlarmForNextWeek()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));

        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        ReminderOccurrence shown = Assert.Single(_harness.Notifier.Shown);
        Assert.Equal(("Legs", new DateOnly(2026, 12, 5)), (shown.RoutineName, shown.Date));
        Assert.Equal([ReminderDecisionKind.Shown], _harness.Listener.Decisions);
        Assert.Equal([ReminderShowOutcome.Shown], _harness.Listener.Shown);
        Assert.Equal(new DateOnly(2026, 12, 12), _harness.Scheduler.Alarm!.Date);
        Assert.Equal((ReminderTrigger.Alarm, ReminderScheduleOutcome.Exact), _harness.Listener.Scheduled[^1]);
    }

    [Fact]
    public async Task AnAlarmThatComesTwiceShowsTheReminderOnce()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));

        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        _ = Assert.Single(_harness.Notifier.Shown);
    }

    [Fact]
    public async Task TwoChecksAtOnceShowTheReminderOnce()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));

        await Task.WhenAll(reminders.CheckAsync(ReminderTrigger.Alarm, Cancel), reminders.CheckAsync(ReminderTrigger.Restart, Cancel));

        _ = Assert.Single(_harness.Notifier.Shown);
    }

    [Fact]
    public async Task ARestartAfterTheAlertDoesNotAlertAgainAndSetsTheAlarmAgain()
    {
        (ScheduleCommands schedule, ReminderCoordinator first) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        await first.CheckAsync(ReminderTrigger.Alarm, Cancel);
        _harness.Scheduler.Cancel();
        (_, ReminderCoordinator second) = _harness.Process();

        await second.CheckAsync(ReminderTrigger.Restart, Cancel);

        _ = Assert.Single(_harness.Notifier.Shown);
        Assert.Equal(new DateOnly(2026, 12, 12), _harness.Scheduler.Alarm!.Date);
    }

    [Fact]
    public async Task ARestartJustAfterTheTimeShowsTheReminderThatTheLostAlarmMissed()
    {
        (ScheduleCommands schedule, _) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 30));
        _harness.Clock.Advance(TimeSpan.FromMinutes(40));
        (_, ReminderCoordinator restarted) = _harness.Process();

        await restarted.CheckAsync(ReminderTrigger.Restart, Cancel);

        Assert.Equal(new DateOnly(2026, 12, 5), Assert.Single(_harness.Notifier.Shown).Date);
    }

    [Fact]
    public async Task AClockMovedBackAndForwardDoesNotAlertTwice()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        _harness.Clock.MoveWallClock(TimeSpan.FromHours(-1));
        await reminders.CheckAsync(ReminderTrigger.ClockChanged, Cancel);
        _harness.Clock.MoveWallClock(TimeSpan.FromHours(1));
        await reminders.CheckAsync(ReminderTrigger.ClockChanged, Cancel);
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        _ = Assert.Single(_harness.Notifier.Shown);
    }

    [Fact]
    public async Task AClockMovedForwardPastTheTimeShowsTheReminderOnce()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(19, 0));

        _harness.Clock.MoveWallClock(TimeSpan.FromMinutes(70));
        await reminders.CheckAsync(ReminderTrigger.ClockChanged, Cancel);
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        _ = Assert.Single(_harness.Notifier.Shown);
    }

    [Fact]
    public async Task AChangeOfTheTimeZoneMovesTheAlarmToTheNewLocalTime()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(19, 0));
        await reminders.WhenIdleAsync(Cancel);
        Assert.Equal(new DateTimeOffset(2026, 12, 5, 19, 0, 0, TimeSpan.Zero), _harness.Scheduler.Alarm!.Due);

        _harness.Clock.Zone = TestZones.Fixed(-5);
        await reminders.CheckAsync(ReminderTrigger.ClockChanged, Cancel);

        Assert.Equal(new DateTimeOffset(2026, 12, 6, 0, 0, 0, TimeSpan.Zero), _harness.Scheduler.Alarm!.Due);
        Assert.Equal(new DateOnly(2026, 12, 5), _harness.Scheduler.Alarm.Date);
        Assert.Empty(_harness.Notifier.Shown);
    }

    [Theory]
    [InlineData(-5)]
    [InlineData(10)]
    public async Task AChangeOfTheTimeZoneAfterTheAlertDoesNotAlertAgain(int offsetHours)
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);
        _ = Assert.Single(_harness.Notifier.Shown);

        _harness.Clock.Zone = TestZones.Fixed(offsetHours);
        await reminders.CheckAsync(ReminderTrigger.ClockChanged, Cancel);
        _harness.Clock.Advance(TimeSpan.FromHours(5));
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);
        _harness.Clock.Advance(TimeSpan.FromHours(20));
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        _ = Assert.Single(_harness.Notifier.Shown);
        Assert.Equal([ReminderDecisionKind.Shown], _harness.Listener.Decisions);
    }

    [Theory]
    [InlineData(31, 1)]
    [InlineData(69, 1)]
    [InlineData(70, 0)]
    [InlineData(71, 0)]
    public async Task AnAlarmThatComesLateShowsTheReminderOnlyInsideTheTolerance(int minutesLate, int shown)
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        _harness.Clock.Advance(TimeSpan.FromMinutes(minutesLate));

        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        Assert.Equal(shown, _harness.Notifier.Shown.Count);
        Assert.Equal(new DateOnly(2026, 12, 12), _harness.Scheduler.Alarm!.Date);
    }

    [Fact]
    public async Task ARejectedAlarmIsReportedAndTheEditStaysAppliedAndALaterCheckSetsTheAlarm()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _harness.Scheduler.Outcome = ReminderScheduleOutcome.Rejected;

        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(19, 0));
        await reminders.WhenIdleAsync(Cancel);

        Assert.Equal((ReminderTrigger.Edited, ReminderScheduleOutcome.Rejected), _harness.Listener.Scheduled[^1]);
        Assert.Null(_harness.Scheduler.Alarm);
        Assert.True((await schedule.ReadAsync(Cancel)).RemindersEnabled);

        _harness.Scheduler.Outcome = ReminderScheduleOutcome.Exact;
        await reminders.CheckAsync(ReminderTrigger.Launch, Cancel);

        Assert.Equal(new DateOnly(2026, 12, 5), _harness.Scheduler.Alarm!.Date);
    }

    [Fact]
    public async Task TheCheckKeepsTheOutcomeOfTheLastAlarmRequestForTheScreen()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        Assert.Equal(ReminderScheduleOutcome.None, reminders.LastScheduled);
        _harness.Scheduler.Outcome = ReminderScheduleOutcome.Rejected;

        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(19, 0));
        await reminders.WhenIdleAsync(Cancel);

        Assert.Equal(ReminderScheduleOutcome.Rejected, reminders.LastScheduled);

        _harness.Scheduler.Outcome = ReminderScheduleOutcome.Exact;
        await reminders.CheckAsync(ReminderTrigger.Launch, Cancel);

        Assert.Equal(ReminderScheduleOutcome.Exact, reminders.LastScheduled);

        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.SetRemindersEnabledAsync(enabled: false, Cancel));
        await reminders.WhenIdleAsync(Cancel);

        Assert.Equal(ReminderScheduleOutcome.None, reminders.LastScheduled);
    }

    [Fact]
    public async Task AnInexactAlarmIsReported()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _harness.Scheduler.Outcome = ReminderScheduleOutcome.Inexact;

        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(19, 0));
        await reminders.WhenIdleAsync(Cancel);

        Assert.Equal((ReminderTrigger.Edited, ReminderScheduleOutcome.Inexact), _harness.Listener.Scheduled[^1]);
    }

    [Fact]
    public async Task SkippingTheOccurrenceMovesTheAlarmToNextWeekAndShowsNothing()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        Guid id = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(19, 0));

        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.SkipAsync(id, new DateOnly(2026, 12, 5), Cancel));
        await reminders.WhenIdleAsync(Cancel);
        _harness.Clock.Advance(TimeSpan.FromMinutes(60));
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        Assert.Equal(new DateOnly(2026, 12, 12), _harness.Scheduler.Alarm!.Date);
        Assert.Empty(_harness.Notifier.Shown);
    }

    [Fact]
    public async Task MovingTheAssignmentMovesTheAlarmToTheNewWeekday()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        Guid id = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(19, 0));

        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.MoveAsync(id, DayOfWeek.Monday, Cancel));
        await reminders.WhenIdleAsync(Cancel);

        Assert.Equal(new DateOnly(2026, 12, 7), _harness.Scheduler.Alarm!.Date);
    }

    [Fact]
    public async Task TurningTheRemindersOffCancelsTheAlarmAndShowsNothing()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(19, 0));

        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.SetRemindersEnabledAsync(enabled: false, Cancel));
        await reminders.WhenIdleAsync(Cancel);
        _harness.Clock.Advance(TimeSpan.FromMinutes(60));
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        Assert.Null(_harness.Scheduler.Alarm);
        Assert.Empty(_harness.Notifier.Shown);
        Assert.Equal((ReminderTrigger.Alarm, ReminderScheduleOutcome.None), _harness.Listener.Scheduled[^1]);
    }

    [Fact]
    public async Task RemovingTheAssignmentCancelsTheAlarmAndTakesItsDecisions()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        Guid id = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);
        Assert.Equal(1, _harness.Database.Scalar("SELECT count(*) FROM reminder_decision"));

        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.RemoveAsync(id, Cancel));
        await reminders.WhenIdleAsync(Cancel);

        Assert.Null(_harness.Scheduler.Alarm);
        Assert.Equal(0, _harness.Database.Scalar("SELECT count(*) FROM reminder_decision"));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
}

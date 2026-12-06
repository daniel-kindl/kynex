using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Schedule;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Schedule;

/// <summary>
/// AC-022 and AC-023: a reminder stays silent during a workout and after the planned occurrence is done, a decided
/// occurrence gets no second alert, and a reminder changes no routine and no workout.
/// </summary>
public sealed class ReminderDecisionTests : IDisposable
{
    private static readonly string[] s_tables =
    [
        "routine", "routine_activity", "routine_target",
        "workout_session", "session_active_period", "session_activity", "working_set", "session_target", "session_rest", "heart_rate_entry",
    ];

    private readonly ReminderHarness _harness = new();

    public void Dispose()
    {
        _harness.Dispose();
    }

    [Fact]
    public async Task AnActiveWorkoutSuppressesTheReminderAndTheOccurrenceStaysDecided()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(19, 0));
        _ = await _harness.Store.Sessions().StartAsync(Cancel);
        _harness.Clock.Advance(TimeSpan.FromMinutes(60));

        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        Assert.Empty(_harness.Notifier.Shown);
        Assert.Equal([ReminderDecisionKind.WorkoutOpen], _harness.Listener.Decisions);
        Assert.Equal(new DateOnly(2026, 12, 12), _harness.Scheduler.Alarm!.Date);
    }

    [Fact]
    public async Task APausedWorkoutSuppressesTheReminder()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(19, 0));
        WorkoutSessionCommands sessions = _harness.Store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel)).Session!.Id;
        _harness.Clock.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.PauseAsync(sessionId, Cancel)).Outcome);
        _harness.Clock.Advance(TimeSpan.FromMinutes(50));

        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        Assert.Empty(_harness.Notifier.Shown);
        Assert.Equal([ReminderDecisionKind.WorkoutOpen], _harness.Listener.Decisions);
    }

    [Fact]
    public async Task ACompletedWorkoutOnTheDateSuppressesTheReminder()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(19, 0));
        _ = await _harness.FinishedWorkoutAsync();
        _harness.Clock.Advance(TimeSpan.FromMinutes(60));

        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        Assert.Empty(_harness.Notifier.Shown);
        Assert.Equal([ReminderDecisionKind.Completed], _harness.Listener.Decisions);
        Assert.Equal(new DateOnly(2026, 12, 12), _harness.Scheduler.Alarm!.Date);
    }

    [Fact]
    public async Task ABlockedNotificationDecidesTheReminderAndItDoesNotComeWhenTheUserAllowsNotifications()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        _harness.Notifier.IsBlocked = true;

        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);
        _harness.Notifier.IsBlocked = false;
        await reminders.CheckAsync(ReminderTrigger.Launch, Cancel);
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        Assert.Empty(_harness.Notifier.Shown);
        Assert.Equal([ReminderDecisionKind.Blocked], _harness.Listener.Decisions);
    }

    [Fact]
    public async Task AFailedShowIsReportedAndIsNotTriedAgain()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        _harness.Notifier.Outcome = ReminderShowOutcome.Failed;

        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        _ = Assert.Single(_harness.Notifier.Shown);
        Assert.Equal([ReminderShowOutcome.Failed], _harness.Listener.Shown);
    }

    [Fact]
    public async Task AReminderChangesNoRoutineAndNoWorkout()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        _ = await _harness.FinishedWorkoutAsync();
        string before = _harness.Database.Dump(s_tables);

        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        Assert.Equal(before, _harness.Database.Dump(s_tables));
        Assert.Equal(1, _harness.Database.Scalar("SELECT count(*) FROM reminder_decision"));
    }

    [Fact]
    public async Task AStoreFailureShowsNothingIsReportedAndALaterCheckShowsTheReminder()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        _harness.Database.Execute("CREATE TRIGGER refuse_decision BEFORE INSERT ON reminder_decision BEGIN SELECT RAISE(ABORT, 'refused'); END;");

        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        Assert.Empty(_harness.Notifier.Shown);
        Assert.Equal([ReminderTrigger.Alarm], _harness.Listener.StoreFailures);
        _harness.Database.Execute("DROP TRIGGER refuse_decision;");
        _harness.Clock.Advance(TimeSpan.FromMinutes(5));

        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        Assert.Equal(new DateOnly(2026, 12, 5), Assert.Single(_harness.Notifier.Shown).Date);
    }

    [Fact]
    public async Task AFaultOfTheNotifierIsReportedAsAFailedShowAndTheAlarmForNextWeekIsStillSet()
    {
        (ScheduleCommands schedule, _) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        (_, ReminderCoordinator reminders) = _harness.Process(new ThrowingNotifier());

        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);

        _ = Assert.IsType<InvalidOperationException>(Assert.Single(_harness.Listener.Faults));
        Assert.Equal([ReminderShowOutcome.Failed], _harness.Listener.Shown);
        Assert.Equal(new DateOnly(2026, 12, 12), _harness.Scheduler.Alarm!.Date);
    }

    [Fact]
    public async Task AFaultOfTheSchedulerIsReportedAsARejectedRequest()
    {
        (ScheduleCommands schedule, _) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(19, 0));
        (_, ReminderCoordinator reminders) = _harness.Process(scheduler: new ThrowingScheduler());

        await reminders.CheckAsync(ReminderTrigger.Launch, Cancel);

        _ = Assert.IsType<InvalidOperationException>(Assert.Single(_harness.Listener.Faults));
        Assert.Equal((ReminderTrigger.Launch, ReminderScheduleOutcome.Rejected), _harness.Listener.Scheduled[^1]);
    }

    [Fact]
    public async Task TheDecisionsOfOldOccurrencesArePruned()
    {
        (ScheduleCommands schedule, ReminderCoordinator reminders) = _harness.Process();
        _ = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        await reminders.CheckAsync(ReminderTrigger.Alarm, Cancel);
        Assert.Equal(1, _harness.Database.Scalar("SELECT count(*) FROM reminder_decision"));

        _harness.Clock.Advance(TimeSpan.FromDays(15));
        await reminders.CheckAsync(ReminderTrigger.Launch, Cancel);

        Assert.Equal(0, _harness.Database.Scalar("SELECT count(*) FROM reminder_decision WHERE occurrence_date = '2026-12-05'"));
    }

    [Theory]
    [InlineData(ReminderDecisionKind.Shown)]
    [InlineData(ReminderDecisionKind.Blocked)]
    [InlineData(ReminderDecisionKind.WorkoutOpen)]
    [InlineData(ReminderDecisionKind.Completed)]
    [InlineData(ReminderDecisionKind.TooLate)]
    [InlineData(ReminderDecisionKind.AlreadyPast)]
    public async Task TheStoreKeepsEachKindOfDecision(ReminderDecisionKind kind)
    {
        (ScheduleCommands schedule, _) = _harness.Process();
        Guid id = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        DateTimeOffset decided = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);
        OccurrenceKey key = new(id, new DateOnly(2026, 12, 5));
        SqliteWorkoutStore store = _harness.Store.Open();

        _ = await store.UpdateAsync("save", unit => { unit.SaveDecision(new ReminderDecision(key, kind, decided)); return 0; }, Cancel);

        ReminderDecision stored = Assert.Single(await store.ReadAsync("read", unit => unit.ListDecisions(new DateOnly(2026, 12, 1)), Cancel));
        Assert.Equal(new ReminderDecision(key, kind, decided), stored);
    }

    [Fact]
    public async Task TheStoreKeepsTheFirstDecisionOfAnOccurrence()
    {
        (ScheduleCommands schedule, _) = _harness.Process();
        Guid id = await _harness.ArrangeAsync(schedule, DayOfWeek.Saturday, new TimeOnly(18, 0));
        DateTimeOffset decided = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);
        OccurrenceKey key = new(id, new DateOnly(2026, 12, 5));
        SqliteWorkoutStore store = _harness.Store.Open();

        _ = await store.UpdateAsync("first", unit => { unit.SaveDecision(new ReminderDecision(key, ReminderDecisionKind.Blocked, decided)); return 0; }, Cancel);
        _ = await store.UpdateAsync("second", unit => { unit.SaveDecision(new ReminderDecision(key, ReminderDecisionKind.Shown, decided.AddMinutes(1))); return 0; }, Cancel);

        ReminderDecision stored = Assert.Single(await store.ReadAsync("read", unit => unit.ListDecisions(new DateOnly(2026, 12, 1)), Cancel));
        Assert.Equal(new ReminderDecision(key, ReminderDecisionKind.Blocked, decided), stored);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private sealed class ThrowingScheduler : IReminderScheduler
    {
        public ReminderScheduleOutcome Schedule(ReminderOccurrence occurrence)
        {
            throw new InvalidOperationException("The platform failed.");
        }

        public void Cancel()
        {
            throw new InvalidOperationException("The platform failed.");
        }
    }

    private sealed class ThrowingNotifier : IReminderNotifier
    {
        public bool IsBlocked => false;

        public ReminderShowOutcome Show(ReminderOccurrence occurrence)
        {
            throw new InvalidOperationException("The platform failed.");
        }
    }
}

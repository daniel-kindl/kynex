using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.Core.Schedule;

/// <summary>
/// Checks the reminders and keeps one alarm for the next one (R-023, AC-023). Each trigger runs the same check, one at
/// a time: the alarm, a restart, a change of the clock, an edit and a launch. The check reads the stored schedule and the
/// history, stores a decision for each due occurrence, and only then shows the notification. So an occurrence gets at most
/// one alert, whatever the order of the triggers. The platform adapters only wake the check, show the notification and set
/// the alarm.
/// </summary>
public sealed class ReminderCoordinator
{
    private const string CHECK = "check-reminders";

    /// <summary>The decisions of the last three days can still matter to a reminder, in any time zone.</summary>
    private const int DECISION_DAYS = 3;

    /// <summary>The decisions of occurrences older than this are deleted: they cannot be due again.</summary>
    private const int RETENTION_DAYS = 14;

    private static readonly TimeSpan s_lookback = TimeSpan.FromDays(3);

    private readonly IWorkoutSessionRepository _repository;
    private readonly TimeProvider _wallClock;
    private readonly IReminderScheduler _scheduler;
    private readonly IReminderNotifier _notifier;
    private readonly IReminderListener _listener;
    private readonly Lock _gate = new();
    private Task _tail = Task.CompletedTask;

    /// <summary>Creates the check and subscribes to the changes of the schedule.</summary>
    /// <param name="repository">The store.</param>
    /// <param name="commands">The schedule commands. An applied change runs the check with <see cref="ReminderTrigger.Edited"/>.</param>
    /// <param name="wallClock">The wall clock and the local time zone of the device.</param>
    /// <param name="scheduler">The platform alarm.</param>
    /// <param name="notifier">The platform notification.</param>
    /// <param name="listener">Receives the outcomes for the log.</param>
    public ReminderCoordinator(
        IWorkoutSessionRepository repository,
        ScheduleCommands commands,
        TimeProvider wallClock,
        IReminderScheduler scheduler,
        IReminderNotifier notifier,
        IReminderListener listener)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(commands);
        ArgumentNullException.ThrowIfNull(wallClock);
        ArgumentNullException.ThrowIfNull(scheduler);
        ArgumentNullException.ThrowIfNull(notifier);
        ArgumentNullException.ThrowIfNull(listener);
        _repository = repository;
        _wallClock = wallClock;
        _scheduler = scheduler;
        _notifier = notifier;
        _listener = listener;
        commands.Changed += OnScheduleChanged;
    }

    /// <summary>
    /// Gets what the platform did with the last request for the next alarm. It is <see cref="ReminderScheduleOutcome.None"/>
    /// before the first check ended. The schedule screen reads it, after the queue is idle, to tell the user when the
    /// platform rejected the alarm.
    /// </summary>
    public ReminderScheduleOutcome LastScheduled { get; private set; }

    /// <summary>
    /// Checks the reminders: shows each reminder that is due and not decided, stores its decision, and sets the alarm for
    /// the next reminder. A failure goes to the listener, and the task still completes.
    /// </summary>
    /// <param name="trigger">Why the check runs. After an alarm, a restart or a clock change, a reminder whose time passed
    /// less than 70 minutes ago is still due. After an edit or a launch it is not due, but it stays the next reminder, so
    /// that the alarm shows it. A reminder that is older than 70 minutes decides as too late.</param>
    /// <param name="cancellationToken">Stops the wait and the store transaction before it starts.</param>
    /// <returns>A task that completes when the check ended.</returns>
    public Task CheckAsync(ReminderTrigger trigger, CancellationToken cancellationToken)
    {
        return Enqueue(() => GuardAsync(trigger, arm: null, cancellationToken)).WaitAsync(cancellationToken);
    }

    /// <summary>Waits until the check handled each request that it received before.</summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes when the queue reached this point.</returns>
    public Task WhenIdleAsync(CancellationToken cancellationToken)
    {
        return Enqueue(static () => Task.CompletedTask).WaitAsync(cancellationToken);
    }

    private static ReminderDecisionKind KindOf(ReminderSuppression suppression, bool blocked)
    {
        return (suppression, blocked) switch
        {
            (ReminderSuppression.WorkoutOpen, _) => ReminderDecisionKind.WorkoutOpen,
            (ReminderSuppression.Completed, _) => ReminderDecisionKind.Completed,
            (ReminderSuppression.TooLate, _) => ReminderDecisionKind.TooLate,
            (_, true) => ReminderDecisionKind.Blocked,
            _ => ReminderDecisionKind.Shown,
        };
    }

    private static async Task RunAfterAsync(Task before, Func<Task> work)
    {
        await before.ConfigureAwait(ConfigureAwaitOptions.SuppressThrowing);
        await work().ConfigureAwait(false);
    }

    private void OnScheduleChanged(object? sender, ScheduleChangedEventArgs e)
    {
        _ = Enqueue(() => GuardAsync(ReminderTrigger.Edited, e, CancellationToken.None));
    }

    /// <summary>Runs one check and sends a store failure to the listener, so that the queue goes on for the next check.</summary>
    /// <param name="trigger">Why the check runs.</param>
    /// <param name="arm">What an edit armed, or null when the check is not an edit.</param>
    /// <param name="cancellationToken">Stops the store transaction before it starts.</param>
    /// <returns>A task that completes when the check ended. It faults only when the token cancels.</returns>
    private async Task GuardAsync(ReminderTrigger trigger, ScheduleChangedEventArgs? arm, CancellationToken cancellationToken)
    {
        try
        {
            await CheckCoreAsync(trigger, arm, cancellationToken).ConfigureAwait(false);
        }
        catch (WorkoutStoreException exception)
        {
            _listener.OnStoreFailed(trigger, exception);
        }
    }

    private async Task CheckCoreAsync(ReminderTrigger trigger, ScheduleChangedEventArgs? arm, CancellationToken cancellationToken)
    {
        DateTimeOffset now = _wallClock.GetUtcNow();
        TimeZoneInfo zone = _wallClock.LocalTimeZone;
        bool blocked = _notifier.IsBlocked;
        bool catchUp = trigger is ReminderTrigger.Alarm or ReminderTrigger.Restart or ReminderTrigger.ClockChanged;
        Decided decided = await _repository.UpdateAsync(CHECK, unit => Decide(unit, now, zone, blocked, catchUp, arm), cancellationToken).ConfigureAwait(false);
        foreach (ReminderDecisionKind kind in decided.Kinds)
        {
            _listener.OnDecided(kind);
        }

        foreach (ReminderOccurrence occurrence in decided.ToShow)
        {
            _listener.OnShown(Show(occurrence));
        }

        ReminderScheduleOutcome scheduled = Schedule(decided.Plan.Next);
        LastScheduled = scheduled;
        _listener.OnScheduled(trigger, scheduled);
    }

    private static Decided Decide(IWorkoutSessionUnit unit, DateTimeOffset now, TimeZoneInfo zone, bool blocked, bool catchUp, ScheduleChangedEventArgs? arm)
    {
        DateOnly today = LocalTimes.DateOf(now, zone);
        WeeklySchedule schedule = unit.ReadSchedule();
        ReminderInput input = new(
            schedule,
            RoutineNames.Read(unit, schedule),
            [.. unit.ListDecisions(today.AddDays(-DECISION_DAYS)).Select(static decision => decision.Key)],
            unit.ListCompletedStarts(now - s_lookback),
            unit.FindOpen() is not null);
        List<ReminderDecisionKind> kinds = [];
        input = MarkPassed(unit, input, now, zone, arm, kinds);
        ReminderPlan plan = ReminderPlanner.Plan(input, now, zone, catchUp);
        List<ReminderOccurrence> toShow = [];
        foreach (DueReminder due in plan.Due.Concat(plan.Expired))
        {
            ReminderDecisionKind kind = KindOf(due.Suppression, blocked);
            unit.SaveDecision(new ReminderDecision(due.Occurrence.Key, kind, now));
            kinds.Add(kind);
            if (kind == ReminderDecisionKind.Shown)
            {
                toShow.Add(due.Occurrence);
            }
        }

        unit.PruneDecisions(today.AddDays(-RETENTION_DAYS));
        return new Decided(plan, kinds, toShow);
    }

    /// <summary>
    /// Stores <see cref="ReminderDecisionKind.AlreadyPast"/> for each reminder that an edit armed after its time, so that
    /// the edit alerts for no time that passed. A reminder that no edit armed stays pending.
    /// </summary>
    /// <param name="unit">The store transaction.</param>
    /// <param name="input">The state before the decisions.</param>
    /// <param name="now">The instant now. It dates the decisions.</param>
    /// <param name="zone">The local time zone now.</param>
    /// <param name="arm">What the edit armed, or null when the check is not an edit.</param>
    /// <param name="kinds">Receives the kind of each decision.</param>
    /// <returns>The state with the new decisions.</returns>
    private static ReminderInput MarkPassed(IWorkoutSessionUnit unit, ReminderInput input, DateTimeOffset now, TimeZoneInfo zone, ScheduleChangedEventArgs? arm, List<ReminderDecisionKind> kinds)
    {
        if (arm is null || (!arm.ArmsAll && arm.ArmedAssignmentId is null))
        {
            return input;
        }

        IReadOnlyList<ReminderOccurrence> passed = ReminderPlanner.Passed(input, arm.ChangedAt, zone, arm.ArmsAll ? null : arm.ArmedAssignmentId);
        foreach (ReminderOccurrence occurrence in passed)
        {
            unit.SaveDecision(new ReminderDecision(occurrence.Key, ReminderDecisionKind.AlreadyPast, now));
            kinds.Add(ReminderDecisionKind.AlreadyPast);
        }

        return input with { Decided = [.. input.Decided, .. passed.Select(static occurrence => occurrence.Key)] };
    }

    /// <summary>Shows a reminder. A failure of the platform is a failed show, so that the alarm for the next reminder still gets set.</summary>
    /// <param name="occurrence">The reminder.</param>
    /// <returns>What the platform did.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The platform can throw anything. The check must go on and set the next alarm.")]
    private ReminderShowOutcome Show(ReminderOccurrence occurrence)
    {
        try
        {
            return _notifier.Show(occurrence);
        }
        catch (Exception exception)
        {
            _listener.OnFault(exception);
            return ReminderShowOutcome.Failed;
        }
    }

    /// <summary>Sets or cancels the alarm. A failure of the platform is a rejected request.</summary>
    /// <param name="next">The next reminder, or null when there is none.</param>
    /// <returns>What the platform did.</returns>
    [System.Diagnostics.CodeAnalysis.SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The platform can throw anything. The check must end and report the outcome.")]
    private ReminderScheduleOutcome Schedule(ReminderOccurrence? next)
    {
        try
        {
            if (next is null)
            {
                _scheduler.Cancel();
                return ReminderScheduleOutcome.None;
            }

            return _scheduler.Schedule(next);
        }
        catch (Exception exception)
        {
            _listener.OnFault(exception);
            return ReminderScheduleOutcome.Rejected;
        }
    }

    /// <summary>Runs work after the work before it, one at a time, in the order of the calls.</summary>
    /// <param name="work">The work.</param>
    /// <returns>The task of the work. It never faults because of the work before.</returns>
    private Task Enqueue(Func<Task> work)
    {
        lock (_gate)
        {
            Task next = RunAfterAsync(_tail, work);
            _tail = next;
            return next;
        }
    }

    private sealed record Decided(ReminderPlan Plan, IReadOnlyList<ReminderDecisionKind> Kinds, IReadOnlyList<ReminderOccurrence> ToShow);
}

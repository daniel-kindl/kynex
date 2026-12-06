using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Schedule;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Schedule;

/// <summary>
/// The setup that the reminder tests share: a store on a temporary file, a manual clock on Saturday 2026-12-05 at 18:00 in
/// UTC, and fakes for the platform. Each call of <see cref="Process"/> opens the store again, as a new process does.
/// </summary>
internal sealed class ReminderHarness : IDisposable
{
    private static readonly DateTimeOffset s_start = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly List<ReminderCoordinator> _processes = [];

    public ReminderHarness()
    {
        Clock = new ManualTimeProvider(s_start);
        Store = new TestStore(Database, _logger, Clock);
    }

    public TemporaryDatabase Database { get; } = new();

    public ManualTimeProvider Clock { get; }

    public FakeReminderScheduler Scheduler { get; } = new();

    public FakeReminderNotifier Notifier { get; } = new();

    public RecordingReminderListener Listener { get; } = new();

    public TestStore Store { get; }

    private static Guid Squat => BuiltInExercises.All.Single(static exercise => string.Equals(exercise.BuiltInKey, "back-squat", StringComparison.Ordinal)).Id;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>
    /// Waits for the checks that a schedule change started in the background, then removes the database. Without the
    /// wait, a check can write a file of the database while the folder goes.
    /// </summary>
    public void Dispose()
    {
        SettleAsync(CancellationToken.None).GetAwaiter().GetResult();
        Database.Dispose();
    }

    /// <summary>
    /// Waits until each process that the harness started has ended the checks that it has queued. A schedule change starts
    /// a check in the background. A test that opens a second process calls this first, so that the checks of the first
    /// process cannot write to the listener, the scheduler and the store of the second process.
    /// </summary>
    /// <param name="cancellationToken">Stops the wait.</param>
    /// <returns>A task that completes when no process has a queued check.</returns>
    public async Task SettleAsync(CancellationToken cancellationToken)
    {
        foreach (ReminderCoordinator reminders in _processes.ToArray())
        {
            await reminders.WhenIdleAsync(cancellationToken).ConfigureAwait(false);
        }
    }

    /// <summary>Opens the store as a new process does, and builds the schedule commands and the reminder check on it.</summary>
    /// <param name="notifier">The notifier of the process. The default is the fake of the harness.</param>
    /// <param name="scheduler">The alarm scheduler of the process. The default is the fake of the harness.</param>
    /// <param name="listener">The listener of the process. The default is the recording listener of the harness.</param>
    /// <returns>The commands and the check of the new process.</returns>
    public (ScheduleCommands Schedule, ReminderCoordinator Reminders) Process(IReminderNotifier? notifier = null, IReminderScheduler? scheduler = null, IReminderListener? listener = null)
    {
        SqliteWorkoutStore store = Store.Open();
        ScheduleCommands schedule = new(store, Clock);
        ReminderCoordinator reminders = new(store, schedule, Clock, scheduler ?? Scheduler, notifier ?? Notifier, listener ?? Listener);
        _processes.Add(reminders);
        return (schedule, reminders);
    }

    /// <summary>
    /// Plans a new routine on a weekday with a reminder time, and turns the reminders on. Each change starts a check in the
    /// background. The method returns after those checks ended, so the test starts from a quiet state.
    /// </summary>
    /// <param name="schedule">The schedule commands.</param>
    /// <param name="day">The weekday.</param>
    /// <param name="time">The reminder time.</param>
    /// <param name="routineName">The name of the new routine.</param>
    /// <returns>The identifier of the assignment.</returns>
    public async Task<Guid> ArrangeAsync(ScheduleCommands schedule, DayOfWeek day, TimeOnly time, string routineName = "Legs")
    {
        Guid routineId = await RoutineAsync(routineName).ConfigureAwait(false);
        Guid id = Guid.NewGuid();
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.AssignAsync(id, routineId, day, Cancel).ConfigureAwait(false));
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.SetReminderTimeAsync(id, time, Cancel).ConfigureAwait(false));
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.SetRemindersEnabledAsync(enabled: true, Cancel).ConfigureAwait(false));
        await SettleAsync(Cancel).ConfigureAwait(false);
        return id;
    }

    /// <summary>Starts a workout, records one set, and completes it two minutes later.</summary>
    /// <returns>The identifier of the session.</returns>
    public async Task<Guid> FinishedWorkoutAsync()
    {
        WorkoutSessionCommands sessions = Store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel).ConfigureAwait(false)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, Squat, Cancel).ConfigureAwait(false)).Outcome);
        Clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), Measurements.Lift(100m, 5), Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, Cancel).ConfigureAwait(false)).Outcome);
        return sessionId;
    }

    private async Task<Guid> RoutineAsync(string name)
    {
        RoutineCommands routines = Store.Routines();
        Guid routineId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.CreateAsync(routineId, name, Cancel).ConfigureAwait(false)).Outcome);
        Guid activityId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.AddActivityAsync(routineId, activityId, Squat, Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.SetTargetsAsync(routineId, activityId, [Measurements.Lift(100m, 5)], Cancel).ConfigureAwait(false)).Outcome);
        return routineId;
    }
}

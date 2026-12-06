using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Schedule;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Schedule;

/// <summary>
/// AC-022 and AC-023: the schedule is stored apart from the workout records. Moving or skipping a planned occurrence
/// changes no routine and no workout, and the reminders are off until the user turns them on.
/// </summary>
public sealed class ScheduleCommandsTests : IDisposable
{
    private const string WORKOUT_TABLES = "workout_session,session_active_period,session_activity,working_set,session_target,session_rest,heart_rate_entry";
    private const string ROUTINE_TABLES = "routine,routine_activity,routine_target";

    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public ScheduleCommandsTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task AFreshStoreHasNoAssignmentAndTheRemindersAreOff()
    {
        ScheduleOverview overview = await _store.Schedule().ReadAsync(Cancel);

        Assert.False(overview.RemindersEnabled);
        Assert.Empty(overview.Planned);
        Assert.Equal(new DateOnly(2026, 12, 5), overview.Today);
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task TheAssignmentsTheirTimesTheSkipsAndTheSwitchSurviveAReopen()
    {
        ScheduleCommands schedule = _store.Schedule();
        Guid routineId = await RoutineAsync("Legs");
        Guid saturday = Guid.NewGuid();
        Guid monday = Guid.NewGuid();
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.AssignAsync(saturday, routineId, DayOfWeek.Saturday, Cancel));
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.AssignAsync(monday, routineId, DayOfWeek.Monday, Cancel));
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.SetReminderTimeAsync(monday, new TimeOnly(7, 45), Cancel));
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.SkipAsync(saturday, new DateOnly(2026, 12, 5), Cancel));
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.SetRemindersEnabledAsync(enabled: true, Cancel));

        ScheduleOverview reopened = await _store.Schedule().ReadAsync(Cancel);

        Assert.True(reopened.RemindersEnabled);
        Assert.Equal(2, reopened.Planned.Count);
        PlannedRoutine first = reopened.Planned.Single(item => item.AssignmentId == saturday);
        Assert.Equal(("Legs", routineId, DayOfWeek.Saturday, true), (first.RoutineName, first.RoutineId, first.Day, first.IsSkipped));
        Assert.Null(first.ReminderTime);
        PlannedRoutine second = reopened.Planned.Single(item => item.AssignmentId == monday);
        Assert.Equal((new TimeOnly(7, 45), false), (second.ReminderTime, second.IsSkipped));
        Assert.Empty(_logger.Entries);
    }

    [Fact]
    public async Task AnAssignmentOfAnUnknownRoutineIsRefusedAndStoresNothing()
    {
        ScheduleCommands schedule = _store.Schedule();

        ScheduleCommandOutcome outcome = await schedule.AssignAsync(Guid.NewGuid(), Guid.NewGuid(), DayOfWeek.Monday, Cancel);

        Assert.Equal(ScheduleCommandOutcome.UnknownRoutine, outcome);
        Assert.Empty((await schedule.ReadAsync(Cancel)).Planned);
    }

    [Fact]
    public async Task EachRefusalGivesItsOutcomeAndChangesNothing()
    {
        ScheduleCommands schedule = _store.Schedule();
        Guid routineId = await RoutineAsync("Legs");
        Guid id = Guid.NewGuid();
        _ = await schedule.AssignAsync(id, routineId, DayOfWeek.Monday, Cancel);
        string before = _database.Dump("schedule_assignment", "schedule_skip", "schedule_setting");
        int changed = 0;
        schedule.Changed += (_, _) => changed++;

        Assert.Equal(ScheduleCommandOutcome.DuplicateIdentifier, await schedule.AssignAsync(id, routineId, DayOfWeek.Friday, Cancel));
        Assert.Equal(ScheduleCommandOutcome.DuplicateAssignment, await schedule.AssignAsync(Guid.NewGuid(), routineId, DayOfWeek.Monday, Cancel));
        Assert.Equal(ScheduleCommandOutcome.UnknownAssignment, await schedule.MoveAsync(Guid.NewGuid(), DayOfWeek.Friday, Cancel));
        Assert.Equal(ScheduleCommandOutcome.UnknownAssignment, await schedule.RemoveAsync(Guid.NewGuid(), Cancel));
        Assert.Equal(ScheduleCommandOutcome.UnknownAssignment, await schedule.SkipAsync(Guid.NewGuid(), new DateOnly(2026, 12, 7), Cancel));
        Assert.Equal(ScheduleCommandOutcome.WrongWeekday, await schedule.SkipAsync(id, new DateOnly(2026, 12, 8), Cancel));
        Assert.Equal(ScheduleCommandOutcome.InvalidTime, await schedule.SetReminderTimeAsync(id, new TimeOnly(7, 0, 30), Cancel));

        Assert.Equal(before, _database.Dump("schedule_assignment", "schedule_skip", "schedule_setting"));
        Assert.Equal(0, changed);
    }

    [Fact]
    public async Task MovingSkippingAndRemovingAnAssignmentChangeNoRoutineAndNoWorkout()
    {
        Guid routineId = await RoutineAsync("Legs");
        _ = await FinishedWorkoutAsync();
        string routinesBefore = _database.Dump(ROUTINE_TABLES.Split(','));
        string workoutsBefore = _database.Dump(WORKOUT_TABLES.Split(','));
        ScheduleCommands schedule = _store.Schedule();
        Guid id = Guid.NewGuid();

        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.AssignAsync(id, routineId, DayOfWeek.Saturday, Cancel));
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.SetReminderTimeAsync(id, new TimeOnly(18, 0), Cancel));
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.SkipAsync(id, new DateOnly(2026, 12, 12), Cancel));
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.UnskipAsync(id, new DateOnly(2026, 12, 12), Cancel));
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.SkipAsync(id, new DateOnly(2026, 12, 12), Cancel));
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.MoveAsync(id, DayOfWeek.Sunday, Cancel));
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.SetRemindersEnabledAsync(enabled: true, Cancel));
        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.RemoveAsync(id, Cancel));

        Assert.Equal(routinesBefore, _database.Dump(ROUTINE_TABLES.Split(',')));
        Assert.Equal(workoutsBefore, _database.Dump(WORKOUT_TABLES.Split(',')));
        Assert.Equal(routineId, (await _store.Routines().ListAsync(Cancel)).Single().Id);
        Assert.Equal(WorkoutSessionState.Completed, Assert.Single(await _store.Sessions().ListCompletedAsync(Cancel)).State);
    }

    [Fact]
    public async Task ARemovedAssignmentTakesItsSkipsAndLeavesTheRoutine()
    {
        ScheduleCommands schedule = _store.Schedule();
        Guid routineId = await RoutineAsync("Legs");
        Guid id = Guid.NewGuid();
        _ = await schedule.AssignAsync(id, routineId, DayOfWeek.Saturday, Cancel);
        _ = await schedule.SkipAsync(id, new DateOnly(2026, 12, 5), Cancel);

        Assert.Equal(ScheduleCommandOutcome.Applied, await schedule.RemoveAsync(id, Cancel));

        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM schedule_assignment"));
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM schedule_skip"));
        Assert.NotNull(await _store.Routines().FindAsync(routineId, Cancel));
    }

    [Fact]
    public async Task AMoveClearsTheSkipsInTheStore()
    {
        ScheduleCommands schedule = _store.Schedule();
        Guid id = Guid.NewGuid();
        _ = await schedule.AssignAsync(id, await RoutineAsync("Legs"), DayOfWeek.Saturday, Cancel);
        _ = await schedule.SkipAsync(id, new DateOnly(2026, 12, 5), Cancel);

        _ = await schedule.MoveAsync(id, DayOfWeek.Sunday, Cancel);

        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM schedule_skip"));
        PlannedRoutine planned = Assert.Single((await _store.Schedule().ReadAsync(Cancel)).Planned);
        Assert.Equal(DayOfWeek.Sunday, planned.Day);
        Assert.False(planned.IsSkipped);
    }

    [Fact]
    public async Task EachCommittedChangeIsReportedOnce()
    {
        ScheduleCommands schedule = _store.Schedule();
        Guid routineId = await RoutineAsync("Legs");
        Guid id = Guid.NewGuid();
        int changed = 0;
        schedule.Changed += (_, _) => changed++;

        _ = await schedule.AssignAsync(id, routineId, DayOfWeek.Saturday, Cancel);
        _ = await schedule.SetReminderTimeAsync(id, new TimeOnly(18, 0), Cancel);
        _ = await schedule.SetRemindersEnabledAsync(enabled: true, Cancel);
        _ = await schedule.SkipAsync(id, new DateOnly(2026, 12, 5), Cancel);
        _ = await schedule.UnskipAsync(id, new DateOnly(2026, 12, 5), Cancel);
        _ = await schedule.MoveAsync(id, DayOfWeek.Sunday, Cancel);
        _ = await schedule.RemoveAsync(id, Cancel);

        Assert.Equal(7, changed);
    }

    [Fact]
    public async Task AWriteThatTheStoreDoesNotCommitGivesStoreFailedAndReportsNothing()
    {
        ScheduleCommands schedule = _store.Schedule();
        Guid routineId = await RoutineAsync("Legs");
        int changed = 0;
        schedule.Changed += (_, _) => changed++;
        _database.Execute("CREATE TRIGGER refuse_assignment BEFORE INSERT ON schedule_assignment BEGIN SELECT RAISE(ABORT, 'refused'); END;");

        ScheduleCommandOutcome outcome = await schedule.AssignAsync(Guid.NewGuid(), routineId, DayOfWeek.Saturday, Cancel);

        Assert.Equal(ScheduleCommandOutcome.StoreFailed, outcome);
        Assert.Equal(0, changed);
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM schedule_assignment"));
    }

    [Fact]
    public async Task TheOverviewGivesTheNextDateOfEachAssignmentFromTheLocalToday()
    {
        ScheduleCommands schedule = _store.Schedule();
        Guid routineId = await RoutineAsync("Legs");
        Guid saturday = Guid.NewGuid();
        Guid monday = Guid.NewGuid();
        _ = await schedule.AssignAsync(saturday, routineId, DayOfWeek.Saturday, Cancel);
        _ = await schedule.AssignAsync(monday, routineId, DayOfWeek.Monday, Cancel);

        ScheduleOverview overview = await schedule.ReadAsync(Cancel);

        Assert.Equal(new DateOnly(2026, 12, 5), overview.Planned.Single(item => item.AssignmentId == saturday).NextDate);
        Assert.Equal(new DateOnly(2026, 12, 7), overview.Planned.Single(item => item.AssignmentId == monday).NextDate);
    }

    [Fact]
    public async Task TheOverviewUsesTheLocalDateOfTheZoneOfTheClock()
    {
        _clock.Zone = TimeZoneInfo.CreateCustomTimeZone("test+10", TimeSpan.FromHours(10), "test+10", "test+10");
        ScheduleCommands schedule = _store.Schedule();
        Guid id = Guid.NewGuid();
        _ = await schedule.AssignAsync(id, await RoutineAsync("Legs"), DayOfWeek.Sunday, Cancel);

        ScheduleOverview overview = await schedule.ReadAsync(Cancel);

        Assert.Equal(new DateOnly(2026, 12, 6), overview.Today);
        Assert.Equal(new DateOnly(2026, 12, 6), Assert.Single(overview.Planned).NextDate);
    }

    [Fact]
    public async Task AnOccurrenceIsDoneWhenAWorkoutStartedOnItsLocalDateAndIsNotDoneByAnEarlierOne()
    {
        ScheduleCommands schedule = _store.Schedule();
        Guid id = Guid.NewGuid();
        _ = await schedule.AssignAsync(id, await RoutineAsync("Legs"), DayOfWeek.Saturday, Cancel);
        Assert.False(Assert.Single((await schedule.ReadAsync(Cancel)).Planned).IsDone);

        _ = await FinishedWorkoutAsync();

        Assert.True(Assert.Single((await schedule.ReadAsync(Cancel)).Planned).IsDone);

        _clock.Advance(TimeSpan.FromDays(7));

        Assert.False(Assert.Single((await schedule.ReadAsync(Cancel)).Planned).IsDone);
    }

    [Fact]
    public async Task AWorkoutThatIsNotCompletedDoesNotCompleteAnOccurrence()
    {
        ScheduleCommands schedule = _store.Schedule();
        _ = await schedule.AssignAsync(Guid.NewGuid(), await RoutineAsync("Legs"), DayOfWeek.Saturday, Cancel);
        _ = await _store.Sessions().StartAsync(Cancel);

        Assert.False(Assert.Single((await schedule.ReadAsync(Cancel)).Planned).IsDone);
    }

    [Fact]
    public async Task TheOverviewShowsTheCurrentNameOfTheRoutine()
    {
        ScheduleCommands schedule = _store.Schedule();
        Guid routineId = await RoutineAsync("Legs");
        _ = await schedule.AssignAsync(Guid.NewGuid(), routineId, DayOfWeek.Saturday, Cancel);

        _ = await _store.Routines().RenameAsync(routineId, "Leg day", Cancel);

        Assert.Equal("Leg day", Assert.Single((await schedule.ReadAsync(Cancel)).Planned).RoutineName);
    }

    [Fact]
    public async Task TheOverviewIsOrderedByWeekdayThenTimeThenName()
    {
        ScheduleCommands schedule = _store.Schedule();
        Guid legs = await RoutineAsync("Legs");
        Guid arms = await RoutineAsync("Arms");
        Guid late = Guid.NewGuid();
        Guid early = Guid.NewGuid();
        Guid none = Guid.NewGuid();
        Guid tuesday = Guid.NewGuid();
        _ = await schedule.AssignAsync(late, legs, DayOfWeek.Monday, Cancel);
        _ = await schedule.SetReminderTimeAsync(late, new TimeOnly(19, 0), Cancel);
        _ = await schedule.AssignAsync(none, arms, DayOfWeek.Monday, Cancel);
        _ = await schedule.AssignAsync(early, arms, DayOfWeek.Tuesday, Cancel);
        _ = await schedule.SetReminderTimeAsync(early, new TimeOnly(6, 0), Cancel);
        _ = await schedule.AssignAsync(tuesday, legs, DayOfWeek.Tuesday, Cancel);

        ScheduleOverview overview = await schedule.ReadAsync(Cancel);

        Assert.Equal([late, none, early, tuesday], overview.Planned.Select(static item => item.AssignmentId));
    }

    [Fact]
    public async Task ReadingTheOverviewStartsNoWriteTransaction()
    {
        CountingRepository counting = new(_store.Open());

        _ = await new ScheduleCommands(counting, _clock).ReadAsync(Cancel);

        Assert.Equal(0, counting.Updates);
        Assert.Equal(1, counting.Reads);
    }

    [Fact]
    public async Task AMigrationFromSchemaFifteenKeepsTheRoutinesAndTheWorkoutsAndGivesAnEmptySchedule()
    {
        SqliteWorkoutStore fifteen = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(15)]);
        Guid routineId = Guid.NewGuid();
        _ = await new RoutineCommands(fifteen).CreateAsync(routineId, "Legs", Cancel);
        // The current start also writes the zone snapshot of schema step 17, so the workout of schema 15 is a row.
        Guid sessionId = Guid.NewGuid();
        _database.Execute(
            $"INSERT INTO workout_session (id, state, revision) VALUES ('{sessionId}', 'active', 1);"
            + $"INSERT INTO session_active_period (session_id, ordinal, started_utc) VALUES ('{sessionId}', 0, '{_clock.GetUtcNow():O}');");

        ScheduleOverview overview = await _store.Schedule().ReadAsync(Cancel);

        Assert.False(overview.RemindersEnabled);
        Assert.Empty(overview.Planned);
        Assert.Equal("Legs", (await _store.Routines().FindAsync(routineId, Cancel))!.Name);
        Assert.Equal(WorkoutSessionState.Active, (await _store.Sessions().FindAsync(sessionId, Cancel))!.State);
        Assert.Equal(StoreSchema.Migrations[^1].Version, _database.Scalar("PRAGMA user_version"));
    }

    private static Guid Squat => BuiltInExercises.All.Single(static exercise => string.Equals(exercise.BuiltInKey, "back-squat", StringComparison.Ordinal)).Id;

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private async Task<Guid> RoutineAsync(string name)
    {
        RoutineCommands routines = _store.Routines();
        Guid routineId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.CreateAsync(routineId, name, Cancel).ConfigureAwait(false)).Outcome);
        Guid activityId = Guid.NewGuid();
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.AddActivityAsync(routineId, activityId, Squat, Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(RoutineCommandOutcome.Applied, (await routines.SetTargetsAsync(routineId, activityId, [Measurements.Lift(100m, 5)], Cancel).ConfigureAwait(false)).Outcome);
        return routineId;
    }

    private async Task<Guid> FinishedWorkoutAsync()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel).ConfigureAwait(false)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, Squat, Cancel).ConfigureAwait(false)).Outcome);
        _clock.Advance(TimeSpan.FromMinutes(2));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), Measurements.Lift(100m, 5), Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, Cancel).ConfigureAwait(false)).Outcome);
        return sessionId;
    }
}

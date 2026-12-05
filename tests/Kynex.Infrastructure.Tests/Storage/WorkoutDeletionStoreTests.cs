using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>
/// AC-013, invariant 3, BK-001 and HC-001 (`IT`): an explicit deletion of a completed workout removes each row of the
/// workout, also its heart rate ledger, and keeps a tombstone with no health data. Only a deletion can remove a heart
/// rate entry. A deleted workout cannot come back.
/// </summary>
public sealed class WorkoutDeletionStoreTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 6, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public WorkoutDeletionStoreTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task AConfirmedDeletionRemovesEachRowOfTheWorkoutAndKeepsATombstone()
    {
        TwoWorkouts workouts = await TwoWorkouts.CreateAsync(_store, _clock);
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);

        SessionCommandResult result = await _store.Sessions().DeleteAsync(workouts.Evening, Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        string[] changes = StoreRows.Changes(before, StoreRows.Read(_database));
        string added = Assert.Single(changes, static change => change.StartsWith("+ ", StringComparison.Ordinal));
        Assert.Equal("+ workout_tombstone: " + workouts.Evening + " | 2 | " + _clock.GetUtcNow().ToString("O", System.Globalization.CultureInfo.InvariantCulture), added);
        Dictionary<string, int> removed = changes
            .Where(static change => change.StartsWith("- ", StringComparison.Ordinal))
            .GroupBy(static change => change[2..change.IndexOf(':', StringComparison.Ordinal)], StringComparer.Ordinal)
            .ToDictionary(static table => table.Key, static table => table.Count(), StringComparer.Ordinal);
        Assert.Equal(
            new Dictionary<string, int>(StringComparer.Ordinal)
            {
                ["heart_rate_entry"] = 5,
                ["session_active_period"] = 1,
                ["session_activity"] = 1,
                ["session_cardio"] = 1,
                ["working_set"] = 2,
                ["workout_session"] = 1,
            },
            removed);
        Assert.Null(await _store.Sessions().FindAsync(workouts.Evening, Cancel));
        Assert.Equal([workouts.Morning], (await _store.Sessions().ListCompletedAsync(Cancel)).Select(static session => session.Id));
    }

    [Fact]
    public async Task ATombstoneHasTheRevisionAfterTheLastCorrection()
    {
        TwoWorkouts workouts = await TwoWorkouts.CreateAsync(_store, _clock);
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().Corrections.ReplaceNotesAsync(workouts.Evening, "First", Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().Corrections.ReplaceNotesAsync(workouts.Evening, "Second", Cancel)).Outcome);
        _clock.Advance(TimeSpan.FromMinutes(5));

        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().DeleteAsync(workouts.Evening, Cancel)).Outcome);

        WorkoutTombstone tombstone = Assert.Single(await new WorkoutSessionCommands(_store.Open(), _clock).ListTombstonesAsync(Cancel));
        Assert.Equal(new WorkoutTombstone(workouts.Evening, 4, _clock.GetUtcNow()), tombstone);
    }

    [Fact]
    public async Task AnOpenWorkoutIsNotDeleted()
    {
        Guid sessionId = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);

        SessionCommandResult result = await _store.Sessions().DeleteAsync(sessionId, Cancel);

        Assert.Equal(SessionCommandOutcome.InvalidState, result.Outcome);
        Assert.Empty(StoreRows.Changes(before, StoreRows.Read(_database)));
    }

    [Fact]
    public async Task ADeletedWorkoutIsNotFoundTheSecondTime()
    {
        TwoWorkouts workouts = await TwoWorkouts.CreateAsync(_store, _clock);
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().DeleteAsync(workouts.Evening, Cancel)).Outcome);

        SessionCommandResult again = await _store.Sessions().DeleteAsync(workouts.Evening, Cancel);

        Assert.Equal(SessionCommandOutcome.NotFound, again.Outcome);
        _ = Assert.Single(await _store.Sessions().ListTombstonesAsync(Cancel));
    }

    [Fact]
    public async Task ADeletedWorkoutCannotComeBack()
    {
        TwoWorkouts workouts = await TwoWorkouts.CreateAsync(_store, _clock);
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().DeleteAsync(workouts.Evening, Cancel)).Outcome);

        _ = Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => _database.Execute($"INSERT INTO workout_session (id, state) VALUES ('{workouts.Evening}', 'completed');"));

        Assert.Null(await _store.Sessions().FindAsync(workouts.Evening, Cancel));
    }

    [Fact]
    public async Task AHeartRateEntryIsDeletedOnlyWithItsWorkout()
    {
        TwoWorkouts workouts = await TwoWorkouts.CreateAsync(_store, _clock);
        string[] ledger = StoreRows.Read(_database)["heart_rate_entry"];

        _ = Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => _database.Execute($"DELETE FROM heart_rate_entry WHERE session_id = '{workouts.Evening}';"));

        Assert.Equal(ledger, StoreRows.Read(_database)["heart_rate_entry"]);
    }

    [Fact]
    public async Task AFailedDeletionChangesNothingAndTheStoreReportsItOnce()
    {
        TwoWorkouts workouts = await TwoWorkouts.CreateAsync(_store, _clock);
        _database.Execute("CREATE TRIGGER test_fail BEFORE DELETE ON workout_session BEGIN SELECT RAISE(ABORT, 'test'); END;");
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);

        SessionCommandResult result = await _store.Sessions().DeleteAsync(workouts.Evening, Cancel);

        Assert.Equal(SessionCommandOutcome.StoreFailed, result.Outcome);
        Assert.Empty(StoreRows.Changes(before, StoreRows.Read(_database)));
        LogEntry failure = Assert.Single(_logger.Entries);
        Assert.Contains(new KeyValuePair<string, object?>("Operation", "delete"), failure.Fields);
        Assert.Empty(await _store.Sessions().ListTombstonesAsync(Cancel));
    }

    [Fact]
    public async Task AMigrationFromSchemaFourteenKeepsTheWorkoutsAndHasNoTombstone()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(14)]);
        Guid sessionId = Guid.NewGuid();
        _database.Execute(
            $"INSERT INTO workout_session (id, state, revision) VALUES ('{sessionId}', 'completed', 3);"
            + $"INSERT INTO session_active_period VALUES ('{sessionId}', 0, '{T0:O}', '{T0.AddMinutes(30):O}');");

        Assert.NotNull(await _store.Sessions().FindAsync(sessionId, Cancel));
        Assert.Empty(await _store.Sessions().ListTombstonesAsync(Cancel));
        Assert.Equal(StoreSchema.Migrations.Count, _database.Scalar("PRAGMA user_version"));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;
}

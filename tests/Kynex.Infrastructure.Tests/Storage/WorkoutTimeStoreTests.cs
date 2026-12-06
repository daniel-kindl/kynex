using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>
/// AC-012, AC-024 and invariant 11 (`IT`): a workout keeps the UTC offset of its start. A time correction keeps each
/// heart rate entry and moves only the inclusion window. A migration keeps the workouts from before this change.
/// </summary>
public sealed class WorkoutTimeStoreTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 6, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan s_prague = TimeSpan.FromHours(1);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0) { Zone = TimeZoneInfo.CreateCustomTimeZone("Test/Prague", s_prague, "Prague", "Prague") };
    private readonly TestStore _store;

    public WorkoutTimeStoreTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task ACorrectedTimeKeepsEachHeartRateEntryAndMovesTheInclusionWindow()
    {
        TwoWorkouts workouts = await TwoWorkoutsOnOneDayAsync();
        HeartRateStore heartRate = new(_store.Open());
        WorkoutSession session = (await _store.Sessions().FindAsync(workouts.Evening, Cancel))!;
        IReadOnlyList<HeartRateEntry> ledger = await heartRate.ReadAsync(workouts.Evening, Cancel);
        string[] rowsBefore = StoreRows.Read(_database)["heart_rate_entry"];
        int[] windowBefore = Minutes(session, HeartRateWindow.Samples(session, ledger));

        DateTimeOffset start = session.StartedAt!.Value.AddMinutes(10);
        SessionCommandResult result = await Corrections().MoveTimesAsync(workouts.Evening, start, session.EndedAt!.Value.AddMinutes(10), Cancel);

        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
        Assert.Equal(rowsBefore, StoreRows.Read(_database)["heart_rate_entry"]);
        IReadOnlyList<HeartRateEntry> ledgerAfter = await heartRate.ReadAsync(workouts.Evening, Cancel);
        Assert.Equal(ledger, ledgerAfter);
        WorkoutSession moved = (await _store.Sessions().FindAsync(workouts.Evening, Cancel))!;
        Assert.Equal([0, 10, 20], windowBefore);
        Assert.Equal([10, 20, 40], Minutes(session, HeartRateWindow.Samples(moved, ledgerAfter)));
    }

    [Fact]
    public async Task AStartStoresTheOffsetOfTheDeviceZone()
    {
        Guid sessionId = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;

        Assert.Equal(60, _database.Scalar($"SELECT utc_offset_minutes FROM workout_session WHERE id = '{sessionId}';"));
        Assert.Equal(s_prague, (await _store.Sessions().FindAsync(sessionId, Cancel))!.UtcOffset);
    }

    [Fact]
    public async Task AnEndAfterTheCurrentTimeIsRefused()
    {
        TwoWorkouts workouts = await TwoWorkoutsOnOneDayAsync();
        WorkoutSession session = (await _store.Sessions().FindAsync(workouts.Evening, Cancel))!;
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);

        SessionCommandResult result = await Corrections().MoveTimesAsync(workouts.Evening, session.StartedAt!.Value, _clock.GetUtcNow().AddMinutes(1), Cancel);

        Assert.Equal(SessionCommandOutcome.InvalidTime, result.Outcome);
        Assert.Empty(StoreRows.Changes(before, StoreRows.Read(_database)));
    }

    [Fact]
    public async Task AMigrationFromSchemaThirteenKeepsTheWorkoutsWithRevisionOneAndNoOffset()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(13)]);
        Guid sessionId = Guid.NewGuid();
        _database.Execute(
            $"INSERT INTO workout_session (id, state) VALUES ('{sessionId}', 'completed');"
            + $"INSERT INTO session_active_period VALUES ('{sessionId}', 0, '{T0:O}', '{T0.AddMinutes(30):O}');");

        WorkoutSession stored = (await _store.Sessions().FindAsync(sessionId, Cancel))!;

        Assert.Equal(1, stored.Revision);
        Assert.Null(stored.Notes);
        Assert.Null(stored.UtcOffset);
        Assert.Equal(StoreSchema.Migrations[^1].Version, _database.Scalar("PRAGMA user_version"));
    }

    [Theory]
    [InlineData("revision = 0")]
    [InlineData("utc_offset_minutes = 900")]
    [InlineData("notes = substr(hex(zeroblob(1001)), 1, 2001)")]
    public async Task StoredCorrectionValuesThatAreNotValidAreAStoreFailure(string change)
    {
        Guid sessionId = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;
        _database.Execute("UPDATE workout_session SET " + change + ";");

        SessionCommandResult result = await _store.Sessions().PauseAsync(sessionId, Cancel);

        Assert.Equal(SessionCommandOutcome.StoreFailed, result.Outcome);
        LogEntry entry = Assert.Single(_logger.Entries);
        Assert.Contains(new KeyValuePair<string, object?>("Outcome", "invalid stored data"), entry.Fields);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static int[] Minutes(WorkoutSession original, IEnumerable<HeartRateEntry> samples)
    {
        return [.. samples.Select(sample => (int)(sample.Receipt.Utc - original.StartedAt!.Value).TotalMinutes)];
    }

    private WorkoutCorrectionCommands Corrections()
    {
        return _store.Sessions().Corrections;
    }

    private Task<TwoWorkouts> TwoWorkoutsOnOneDayAsync()
    {
        return TwoWorkouts.CreateAsync(_store, _clock);
    }
}

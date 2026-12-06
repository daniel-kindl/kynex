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
/// AC-016 and HR-001 step 1: the heart rate ledger of a session keeps each observation and each sensor event unchanged,
/// in the order of receipt. AC-007 and invariant 3: a session edit does not change the ledger.
/// </summary>
public sealed class HeartRateLedgerTests : IDisposable
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);
    private static readonly HeartRateSensor s_chestStrap = new("A0:B1:C2:D3:E4:F5", "Test strap");
    private static readonly HeartRateSensor s_watch = new("11:22:33:44:55:66", string.Empty);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public HeartRateLedgerTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task TheLedgerKeepsEachEntryAndItsOrderAfterAReopen()
    {
        Guid sessionId = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;
        HeartRateEntry[] entries =
        [
            HeartRateEntry.Event(HeartRateEntryKind.Connected, s_chestStrap, At(0)),
            HeartRateEntry.Sample(s_chestStrap, 121, SensorContact.Detected, At(1)),
            HeartRateEntry.Sample(s_chestStrap, 0, SensorContact.NotDetected, At(1)),
            HeartRateEntry.Sample(s_chestStrap, 65535, SensorContact.NotSupported, At(2)),
            HeartRateEntry.Event(HeartRateEntryKind.Stale, s_chestStrap, At(8)),
            HeartRateEntry.Event(HeartRateEntryKind.Disconnected, s_chestStrap, At(9)),
            HeartRateEntry.Event(HeartRateEntryKind.PermissionDenied, sensor: null, At(10)),
            HeartRateEntry.Event(HeartRateEntryKind.SourceChanged, s_watch, At(11)),
            HeartRateEntry.Sample(s_watch, 98, SensorContact.NotSupported, At(12)),
        ];

        await AppendAsync(sessionId, entries);

        Assert.Equal(entries, await ReadAsync(sessionId));
    }

    [Fact]
    public async Task EachSessionHasItsOwnLedger()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid first = (await sessions.StartAsync(Cancel)).Session!.Id;
        await AppendAsync(first, [HeartRateEntry.Sample(s_chestStrap, 120, SensorContact.Detected, At(1))]);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(first, Cancel)).Outcome);
        Guid second = (await sessions.StartAsync(Cancel)).Session!.Id;
        await AppendAsync(second, [HeartRateEntry.Sample(s_watch, 90, SensorContact.NotSupported, At(2))]);

        Assert.Equal(120, Assert.Single(await ReadAsync(first)).BeatsPerMinute);
        Assert.Equal(90, Assert.Single(await ReadAsync(second)).BeatsPerMinute);
    }

    [Fact]
    public async Task ASessionWithNoObservationsHasAnEmptyLedger()
    {
        Guid sessionId = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;

        Assert.Empty(await ReadAsync(sessionId));
    }

    [Fact]
    public async Task TheLastEntryIsTheLastInTheOrderOfReceiptOrNullForAnEmptyLedger()
    {
        Guid sessionId = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;
        Assert.Null(await new HeartRateStore(_store.Open()).FindLastAsync(sessionId, Cancel));

        await AppendAsync(sessionId, [
            HeartRateEntry.Event(HeartRateEntryKind.Connected, s_chestStrap, At(0)),
            HeartRateEntry.Sample(s_chestStrap, 121, SensorContact.Detected, At(1)),
            HeartRateEntry.Event(HeartRateEntryKind.Stopped, s_chestStrap, At(1)),
        ]);

        Assert.Equal(HeartRateEntry.Event(HeartRateEntryKind.Stopped, s_chestStrap, At(1)), await new HeartRateStore(_store.Open()).FindLastAsync(sessionId, Cancel));
    }

    [Fact]
    public async Task AnEntryForAnUnknownSessionIsRefusedAndNothingIsKept()
    {
        Guid sessionId = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;

        _ = await Assert.ThrowsAsync<WorkoutStoreException>(() => AppendAsync(Guid.NewGuid(), [HeartRateEntry.Sample(s_chestStrap, 120, SensorContact.Detected, At(1))]));

        Assert.Empty(await ReadAsync(sessionId));
        Assert.Equal(0, _database.Scalar("SELECT count(*) FROM heart_rate_entry"));
    }

    [Fact]
    public async Task ThePreferredSensorSurvivesAReopenAndTheUserCanReplaceOrForgetIt()
    {
        SqliteWorkoutStore store = _store.Open();
        Assert.Null(await store.ReadAsync("find-sensor", static unit => unit.FindPreferredSensor(), Cancel));

        _ = await store.UpdateAsync("prefer", static unit => { unit.SavePreferredSensor(s_chestStrap); return 0; }, Cancel);
        Assert.Equal(s_chestStrap, await _store.Open().ReadAsync("find-sensor", static unit => unit.FindPreferredSensor(), Cancel));

        _ = await store.UpdateAsync("prefer", static unit => { unit.SavePreferredSensor(s_watch); return 0; }, Cancel);
        Assert.Equal(s_watch, await _store.Open().ReadAsync("find-sensor", static unit => unit.FindPreferredSensor(), Cancel));

        _ = await store.UpdateAsync("forget", static unit => { unit.ForgetPreferredSensor(); return 0; }, Cancel);
        Assert.Null(await _store.Open().ReadAsync("find-sensor", static unit => unit.FindPreferredSensor(), Cancel));
    }

    [Fact]
    public async Task ASensorThatChangesItsNameKeepsItsIdentityAndTheNewName()
    {
        Guid sessionId = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;
        HeartRateSensor renamed = s_chestStrap with { Name = "Renamed strap" };

        await AppendAsync(sessionId, [HeartRateEntry.Event(HeartRateEntryKind.Connected, s_chestStrap, At(0))]);
        _ = await _store.Open().UpdateAsync("prefer", static unit => { unit.SavePreferredSensor(s_chestStrap); return 0; }, Cancel);
        _ = await _store.Open().UpdateAsync("prefer", unit => { unit.SavePreferredSensor(renamed); return 0; }, Cancel);

        Assert.Equal(renamed, await _store.Open().ReadAsync("find-sensor", static unit => unit.FindPreferredSensor(), Cancel));
        Assert.Equal(1, _database.Scalar("SELECT count(*) FROM heart_rate_sensor"));
    }

    [Fact]
    public async Task SessionEditsDuringARecordingDoNotChangeTheLedger()
    {
        WorkoutSessionCommands sessions = _store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel)).Session!.Id;
        Guid squat = BuiltInExercises.All.Single(static exercise => string.Equals(exercise.BuiltInKey, "back-squat", StringComparison.Ordinal)).Id;
        Guid first = Guid.NewGuid();
        Guid second = Guid.NewGuid();
        Guid kept = Guid.NewGuid();
        Guid removed = Guid.NewGuid();
        HeartRateEntry[] entries =
        [
            HeartRateEntry.Event(HeartRateEntryKind.Connected, s_chestStrap, At(0)),
            HeartRateEntry.Sample(s_chestStrap, 110, SensorContact.Detected, At(1)),
            HeartRateEntry.Sample(s_chestStrap, 112, SensorContact.Detected, At(2)),
        ];
        await AppendAsync(sessionId, entries);

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, first, squat, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, second, squat, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.MoveActivityAsync(sessionId, second, 0, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, first, kept, Measurements.Lift(100m, 5), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, first, removed, Measurements.Lift(100m, 5), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CorrectSetAsync(sessionId, kept, Measurements.Lift(102.5m, 4), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RemoveSetAsync(sessionId, removed, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RemoveActivityAsync(sessionId, second, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.PauseAsync(sessionId, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.ResumeAsync(sessionId, Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, Cancel)).Outcome);

        Assert.Equal(entries, await ReadAsync(sessionId));
    }

    [Fact]
    public async Task TheStoreRefusesAChangeToAStoredEntry()
    {
        Guid sessionId = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;
        await AppendAsync(sessionId, [HeartRateEntry.Sample(s_chestStrap, 120, SensorContact.Detected, At(1))]);

        _ = Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => _database.Execute("UPDATE heart_rate_entry SET beats_per_minute = 60;"));

        Assert.Equal(120, Assert.Single(await ReadAsync(sessionId)).BeatsPerMinute);
    }

    [Fact]
    public async Task AMigrationFromSchemaElevenKeepsTheSessionsAndGivesAnEmptyLedger()
    {
        _ = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(11)]);
        Guid sessionId = InsertActiveSession();

        Assert.NotNull(await _store.Sessions().FindAsync(sessionId, Cancel));
        Assert.Empty(await ReadAsync(sessionId));
        Assert.Null(await _store.Open().ReadAsync("find-sensor", static unit => unit.FindPreferredSensor(), Cancel));
    }

    [Fact]
    public async Task AnInterruptionWithNoSensorIsStoredAndReadBack()
    {
        Guid sessionId = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;
        HeartRateEntry interruption = HeartRateEntry.Event(HeartRateEntryKind.Interrupted, sensor: null, At(40));

        await AppendAsync(sessionId, [HeartRateEntry.Sample(s_chestStrap, 120, SensorContact.Detected, At(1)), interruption]);

        Assert.Equal(interruption, (await ReadAsync(sessionId))[^1]);
    }

    [Fact]
    public async Task AMigrationFromSchemaTwelveKeepsTheLedgerInOrderAndKeepsItImmutable()
    {
        SqliteWorkoutStore twelve = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(12)]);
        Guid sessionId = InsertActiveSession();
        HeartRateEntry[] before =
        [
            HeartRateEntry.Event(HeartRateEntryKind.Connected, s_chestStrap, At(0)),
            HeartRateEntry.Sample(s_chestStrap, 120, SensorContact.Detected, At(1)),
            HeartRateEntry.Event(HeartRateEntryKind.Stopped, s_chestStrap, At(2)),
        ];
        foreach (HeartRateEntry entry in before)
        {
            _ = await twelve.UpdateAsync("append-heart-rate", unit => { unit.AppendHeartRate(sessionId, entry); return 0; }, Cancel);
        }

        Assert.Equal(before, await ReadAsync(sessionId));
        Assert.Equal(StoreSchema.Migrations[^1].Version, _database.Scalar("PRAGMA user_version"));
        _ = Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => _database.Execute("UPDATE heart_rate_entry SET beats_per_minute = 60;"));
        _ = Assert.Throws<Microsoft.Data.Sqlite.SqliteException>(() => _database.Execute("UPDATE heart_rate_entry SET kind = 'unknown' WHERE sequence = 1;"));
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    private static HeartRateReceipt At(int seconds)
    {
        return new HeartRateReceipt(T0.AddSeconds(seconds), TimeSpan.FromSeconds(1000 + seconds));
    }

    /// <summary>Inserts an active session as an older schema keeps it, without the columns of later steps.</summary>
    private Guid InsertActiveSession()
    {
        Guid sessionId = Guid.NewGuid();
        _database.Execute(
            $"INSERT INTO workout_session (id, state) VALUES ('{sessionId}', 'active');"
            + $"INSERT INTO session_active_period VALUES ('{sessionId}', 0, '{T0:O}', NULL);");
        return sessionId;
    }

    private async Task AppendAsync(Guid sessionId, IEnumerable<HeartRateEntry> entries)
    {
        foreach (HeartRateEntry entry in entries)
        {
            _ = await _store.Open().UpdateAsync("append-heart-rate", unit => { unit.AppendHeartRate(sessionId, entry); return 0; }, Cancel).ConfigureAwait(false);
        }
    }

    private Task<IReadOnlyList<HeartRateEntry>> ReadAsync(Guid sessionId)
    {
        return _store.Open().ReadAsync("read-heart-rate", unit => unit.ReadHeartRate(sessionId), Cancel);
    }
}

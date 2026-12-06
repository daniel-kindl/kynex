using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HealthSync;
using Kynex.Infrastructure.HealthSync;
using Kynex.Infrastructure.Storage;
using Kynex.Infrastructure.Tests.Storage;
using Xunit;
using static Kynex.Infrastructure.Tests.HealthSync.HealthSyncTestStore;

namespace Kynex.Infrastructure.Tests.HealthSync;

/// <summary>
/// AC-032 and HC-001 (`IT`): the SQLite store keeps one projection per origin package, record type and record ID, and
/// the change token, across a restart. Imports with the same times as a Kynex workout change no workout row. An update
/// replaces a projection, and a change log deletion removes it. A full read removes each projection of its window that it
/// no longer returns, and keeps the others. A failed commit keeps the projections and the old token.
/// </summary>
public sealed class HealthImportStoreTests : IDisposable
{
    private const string RUNNER = "com.example.runner";
    private const string WATCH = "com.example.watch";

    private readonly HealthSyncTestStore _test = new();
    private readonly FakeHealthPlatform _platform;
    private readonly TemporaryDatabase _database;

    public HealthImportStoreTests()
    {
        _platform = _test.Platform;
        _database = _test.Database;
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _test.Dispose();
    }

    [Fact]
    public async Task TheProjectionsAndTheTokenSurviveARestart()
    {
        DateTimeOffset start = new(2026, 12, 4, 18, 30, 0, TimeSpan.FromHours(-5));
        ExternalExerciseSession older = FakeHealthPlatform.Session(RUNNER, "r-1", start, TimeSpan.FromMinutes(45)) with { ExerciseType = HealthExerciseType.Biking };
        ExternalExerciseSession newer = FakeHealthPlatform.Session(WATCH, "w-1", start.AddHours(3), TimeSpan.FromMinutes(20)) with { AppLabel = null, UtcOffset = null };
        _platform.Write(older);
        _platform.Write(newer);
        _ = await _test.RunAsync();

        SqliteHealthSyncStore reopened = new(_test.Store.Open());
        IReadOnlyList<ImportedSession> imported = await reopened.ListImportedAsync(Cancel);
        HealthImportSnapshot state = await reopened.ReadImportAsync(Cancel);

        Assert.Equal([newer.ToProjection(), older.ToProjection()], imported);
        Assert.Equal(new HealthImportSnapshot(_platform.CurrentToken, HistoryLimited: false, Projections: 2), state);
    }

    [Fact]
    public async Task ImportsWithTheTimesOfAKynexWorkoutChangeNoWorkoutRow()
    {
        TwoWorkouts workouts = await TwoWorkouts.CreateAsync(_test.Store, _test.Clock);
        _ = await _test.RunAsync();
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);
        HealthExportSnapshot export = await new SqliteHealthSyncStore(_test.Store.Open()).ReadExportAsync(Cancel);
        Assert.Contains(export.Workouts, workout => workout.SessionId == workouts.Evening);
        DateTimeOffset evening = T0.AddHours(11);
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-1", evening, TimeSpan.FromMinutes(40)));
        _platform.Write(FakeHealthPlatform.Session(WATCH, "w-1", evening, TimeSpan.FromMinutes(40)));

        _ = await _test.RunAsync();

        string[] changed = [.. StoreRows.Changes(before, StoreRows.Read(_database)).Select(static change => change[2..change.IndexOf(':', StringComparison.Ordinal)]).Distinct(StringComparer.Ordinal).Order(StringComparer.Ordinal)];
        Assert.Equal(["health_import", "health_sync_state"], changed, StringComparer.Ordinal);
        Assert.Equal(2, StoreRows.Read(_database)["health_import"].Length);
    }

    [Fact]
    public async Task AnUpdateReplacesTheRowAndAChangeLogDeletionRemovesIt()
    {
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-1", T0, TimeSpan.FromMinutes(40)));
        _platform.Write(FakeHealthPlatform.Session(WATCH, "w-1", T0, TimeSpan.FromMinutes(40)));
        _ = await _test.RunAsync();

        ExternalExerciseSession updated = FakeHealthPlatform.Session(RUNNER, "r-1", T0, TimeSpan.FromMinutes(50));
        _platform.Write(updated);
        _platform.Remove("w-1");
        _ = await _test.RunAsync();

        Assert.Equal([updated.ToProjection()], await new SqliteHealthSyncStore(_test.Store.Open()).ListImportedAsync(Cancel));
    }

    [Fact]
    public async Task AFullReadWindowRemovesEachCopyOfTheWindowThatTheBatchDoesNotHave()
    {
        SqliteHealthSyncStore store = new(_test.Store.Open());
        HealthInterval window = new(T0.AddDays(-30), T0);
        ImportedSession before = FakeHealthPlatform.Session(RUNNER, "r-0", window.Start.AddMinutes(-1), TimeSpan.FromMinutes(40)).ToProjection();
        ImportedSession atStart = FakeHealthPlatform.Session(RUNNER, "r-start", window.Start, TimeSpan.FromMinutes(40)).ToProjection();
        ImportedSession missing = FakeHealthPlatform.Session(RUNNER, "r-1", T0.AddDays(-2), TimeSpan.FromMinutes(40)).ToProjection();
        ImportedSession returned = FakeHealthPlatform.Session(WATCH, "r-1", T0.AddDays(-1), TimeSpan.FromMinutes(40)).ToProjection();
        ImportedSession atEnd = FakeHealthPlatform.Session(WATCH, "w-end", window.End, TimeSpan.FromMinutes(40)).ToProjection();
        ImportedSession after = FakeHealthPlatform.Session(WATCH, "w-after", window.End.AddMinutes(1), TimeSpan.FromMinutes(40)).ToProjection();
        _ = await store.ApplyImportAsync(new HealthImportBatch([before, atStart, missing, returned, atEnd, after], [], "t-1", HistoryLimited: false), Cancel);

        int removed = await store.ApplyImportAsync(new HealthImportBatch([returned], [], "t-2", HistoryLimited: true, window), Cancel);

        Assert.Equal(3, removed);
        Assert.Equal([after, returned, before], await store.ListImportedAsync(Cancel));
        Assert.Equal(new HealthImportSnapshot("t-2", HistoryLimited: true, Projections: 3), await store.ReadImportAsync(Cancel));
    }

    [Fact]
    public async Task AnExpiredTokenLimitsTheStoredHistory()
    {
        _ = await _test.RunAsync();
        HealthImportSnapshot first = await new SqliteHealthSyncStore(_test.Store.Open()).ReadImportAsync(Cancel);
        _ = _platform.ExpiredTokens.Add(first.ChangeToken!);

        _ = await _test.RunAsync();

        Assert.Equal(
            ["1 | " + StoredValue.ToText(_test.Clock.GetUtcNow()) + " | " + _platform.CurrentToken + " | 1"],
            StoreRows.Read(_database)["health_sync_state"],
            StringComparer.Ordinal);
    }

    [Fact]
    public async Task AFailedCommitKeepsTheProjectionsAndTheOldToken()
    {
        _platform.Write(FakeHealthPlatform.Session(RUNNER, "r-1", T0, TimeSpan.FromMinutes(40)));
        _ = await _test.RunAsync();
        _platform.Remove("r-1");
        _platform.Write(FakeHealthPlatform.Session(WATCH, "w-1", T0, TimeSpan.FromMinutes(40)));
        _database.Execute("CREATE TRIGGER test_fail BEFORE UPDATE ON health_sync_state BEGIN SELECT RAISE(ABORT, 'test'); END;");
        SortedDictionary<string, string[]> before = StoreRows.Read(_database);

        _ = await _test.RunAsync();

        Assert.Empty(StoreRows.Changes(before, StoreRows.Read(_database)));
        Assert.Contains("store-failed WorkoutStoreException", _test.Listener.Events, StringComparer.Ordinal);
    }
}

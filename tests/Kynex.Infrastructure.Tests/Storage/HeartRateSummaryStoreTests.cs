using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Kynex.Infrastructure.Benchmarks;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>
/// The stored heart rate summary of a completed workout (AC-039, #101). A read uses it in place of the samples. It
/// counts only for the workout revision and the zone revision that it was made for, so a correction, a recalculation
/// and a delete never show an old value.
/// </summary>
public sealed class HeartRateSummaryStoreTests : IDisposable
{
    private const string COUNT = "SELECT count(*) FROM heart_rate_summary;";
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);
    private static readonly DateOnly s_seedDate = DateOnly.FromDateTime(T0.UtcDateTime);

    private readonly TemporaryDatabase _database = new();
    private readonly CollectingLogger<SqliteWorkoutStore> _logger = new();
    private readonly ManualTimeProvider _clock = new(T0);
    private readonly TestStore _store;

    public HeartRateSummaryStoreTests()
    {
        _store = new TestStore(_database, _logger, _clock);
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task AReadSavesTheSummaryOfEachWorkoutAndTheNextReadGivesTheSameValues()
    {
        await SeedNewestAsync(3);

        IReadOnlyList<WorkoutProgress> first = await ListProgressAsync();

        Assert.Equal(3, _database.Scalar(COUNT));
        IReadOnlyList<WorkoutProgress> second = await ListProgressAsync();
        Assert.Equal(first.Select(static workout => Values(workout.HeartRate)), second.Select(static workout => Values(workout.HeartRate)), StringComparer.Ordinal);
        foreach (WorkoutProgress workout in second)
        {
            Assert.Equal(await CalculatedAsync(workout), Values(workout.HeartRate));
        }

        Assert.All(second, static workout => Assert.True(workout.HeartRate.IsAvailable));
    }

    [Fact]
    public async Task TheReadUsesTheStoredSummaryInPlaceOfTheSamples()
    {
        await SeedNewestAsync(1);
        Guid id = PerfWorkload.SessionId(PerfWorkload.SessionCount - 1);
        _ = await ListProgressAsync();

        // A stored summary that the samples cannot give shows that the read does not read the samples again.
        _database.Execute("UPDATE heart_rate_summary SET peak_bpm = 250;");
        WorkoutProgress workout = Assert.Single(await ListProgressAsync());

        Assert.Equal(id, workout.Session.Id);
        Assert.Equal(250, workout.HeartRate.PeakBpm);
    }

    [Fact]
    public async Task ACorrectionOfTheTimesMakesTheReadCalculateTheSummaryAgain()
    {
        await SeedNewestAsync(1);
        WorkoutProgress before = Assert.Single(await ListProgressAsync());
        DateTimeOffset start = before.Session.StartedAt!.Value;

        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().Corrections.MoveTimesAsync(before.Session.Id, start, start.AddMinutes(10), Cancel)).Outcome);
        WorkoutProgress after = Assert.Single(await ListProgressAsync());

        Assert.Equal(TimeSpan.FromMinutes(10), after.HeartRate.Eligible);
        Assert.NotEqual(before.HeartRate.Eligible, after.HeartRate.Eligible);
        Assert.Equal(await CalculatedAsync(after), Values(after.HeartRate));
        Assert.Equal(1, _database.Scalar(COUNT));
        Assert.Equal(after.Session.Revision, _database.Scalar("SELECT session_revision FROM heart_rate_summary;"));
    }

    [Fact]
    public async Task ARecalculationWithNewZonesMakesTheReadCalculateTheZoneTimesAgain()
    {
        await SeedNewestAsync(1);
        WorkoutProgress before = Assert.Single(await ListProgressAsync());
        Assert.Equal(ZoneState.NotConfigured, before.HeartRate.Zones.State);
        Assert.True(ZoneSettings.TryCreate(age: null, maximumBpm: 190, [50, 60, 70, 80, 90, 100], out ZoneSettings? settings));
        _ = await _store.Open().UpdateAsync("fixture", unit =>
        {
            unit.SaveZoneSettings(settings);
            return true;
        }, Cancel);

        Assert.Equal(ZoneRecalculation.Applied, await _store.Sessions().Progress.RecalculateAsync(before.Session.Id, Cancel));
        WorkoutProgress after = Assert.Single(await ListProgressAsync());

        Assert.Equal(ZoneState.Calculated, after.HeartRate.Zones.State);
        Assert.Equal(await CalculatedAsync(after), Values(after.HeartRate));
        Assert.Equal(after.Current!.Revision, _database.Scalar("SELECT zone_revision FROM heart_rate_summary;"));
    }

    [Fact]
    public async Task ADeleteRemovesTheSummaryOfTheWorkout()
    {
        await SeedNewestAsync(2);
        _ = await ListProgressAsync();
        Guid id = PerfWorkload.SessionId(PerfWorkload.SessionCount - 1);

        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().DeleteAsync(id, Cancel)).Outcome);

        Assert.Equal(1, _database.Scalar(COUNT));
        _ = Assert.Single(await ListProgressAsync());
    }

    [Fact]
    public async Task TheDetailReadUsesAndSavesTheSameSummary()
    {
        await SeedNewestAsync(1);
        Guid id = PerfWorkload.SessionId(PerfWorkload.SessionCount - 1);

        WorkoutProgress? detail = await _store.Sessions().Progress.FindAsync(id, Cancel);

        Assert.NotNull(detail);
        Assert.Equal(1, _database.Scalar(COUNT));
        WorkoutProgress listed = Assert.Single(await ListProgressAsync());
        Assert.Equal(Values(detail.HeartRate), Values(listed.HeartRate));
    }

    [Fact]
    public async Task AFailedSaveOfTheSummaryKeepsTheValuesOfTheRead()
    {
        await SeedNewestAsync(1);
        Guid id = PerfWorkload.SessionId(PerfWorkload.SessionCount - 1);
        CountingRepository repository = new(_store.Open()) { FailsUpdates = true };
        ProgressCommands progress = new(repository, _clock);

        WorkoutProgress workout = (await progress.FindAsync(id, Cancel))!;

        Assert.Equal(1, repository.Updates);
        Assert.Equal(0, _database.Scalar(COUNT));
        Assert.Equal(await CalculatedAsync(workout), Values(workout.HeartRate));
    }

    [Fact]
    public async Task AReadOfStoredSummariesStartsNoWrite()
    {
        await SeedNewestAsync(2);
        _ = await ListProgressAsync();
        CountingRepository repository = new(_store.Open());

        _ = await new ProgressCommands(repository, _clock).FindAsync(PerfWorkload.SessionId(PerfWorkload.SessionCount - 1), Cancel);

        Assert.Equal(0, repository.Updates);
        Assert.Equal(1, repository.Reads);
    }

    [Fact]
    public async Task AWorkoutThatIsNotCompletedGetsNoStoredSummaryAndItsSummaryAfterTheEndIsNew()
    {
        Guid id = (await _store.Sessions().StartAsync(Cancel)).Session!.Id;
        _clock.Advance(TimeSpan.FromMinutes(10));

        WorkoutProgress? open = await _store.Sessions().Progress.FindAsync(id, Cancel);

        Assert.Equal(TimeSpan.FromMinutes(10), open!.HeartRate.Eligible);
        Assert.Equal(0, _database.Scalar(COUNT));
        _clock.Advance(TimeSpan.FromMinutes(10));
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().CompleteAsync(id, Cancel)).Outcome);
        WorkoutProgress completed = Assert.Single(await ListProgressAsync());
        Assert.Equal(TimeSpan.FromMinutes(20), completed.HeartRate.Eligible);
        Assert.Equal(1, _database.Scalar(COUNT));
    }

    [Fact]
    public async Task ASaveForAnOldRevisionOrADeletedWorkoutKeepsNothing()
    {
        await SeedNewestAsync(2);
        Guid corrected = PerfWorkload.SessionId(PerfWorkload.SessionCount - 2);
        Guid deleted = PerfWorkload.SessionId(PerfWorkload.SessionCount - 1);
        WorkoutProgress before = (await _store.Sessions().Progress.FindAsync(corrected, Cancel))!;
        _database.Execute("DELETE FROM heart_rate_summary;");
        DateTimeOffset start = before.Session.StartedAt!.Value;
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().Corrections.MoveTimesAsync(corrected, start, start.AddMinutes(10), Cancel)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await _store.Sessions().DeleteAsync(deleted, Cancel)).Outcome);

        _ = await _store.Open().UpdateAsync("late save", unit =>
        {
            unit.SaveHeartRateSummary(corrected, before.Session.Revision, -1, before.HeartRate);
            unit.SaveHeartRateSummary(deleted, 1, -1, before.HeartRate);
            return true;
        }, Cancel);

        Assert.Equal(0, _database.Scalar(COUNT));
    }

    [Fact]
    public async Task AStoreFromSchemaTwentyGetsTheSummaryOfAnOldWorkoutAtTheFirstRead()
    {
        SqliteWorkoutStore legacy = SqliteWorkoutStore.Open(_database.Path, _logger, [.. StoreSchema.Migrations.Take(20)]);
        // The current fixture writer binds rest_seconds. Remove it before the upgrade.
        _database.Execute("ALTER TABLE working_set ADD COLUMN rest_seconds INTEGER;");
        await SeedNewestAsync(1, legacy);
        _database.Execute("ALTER TABLE working_set DROP COLUMN rest_seconds;");
        Assert.Equal(20, _database.Scalar("PRAGMA user_version"));

        WorkoutProgress workout = Assert.Single(await ListProgressAsync());

        Assert.Equal(StoreSchema.Migrations[^1].Version, _database.Scalar("PRAGMA user_version"));
        Assert.Equal(PerfWorkload.SamplesPerSession, _database.Scalar("SELECT count(*) FROM heart_rate_entry WHERE kind = 'sample';"));
        Assert.Equal(1, _database.Scalar(COUNT));
        Assert.Equal(await CalculatedAsync(workout), Values(workout.HeartRate));
    }

    private async Task<IReadOnlyList<WorkoutProgress>> ListProgressAsync()
    {
        IReadOnlyList<WorkoutSession> completed = await _store.Sessions().ListCompletedAsync(Cancel).ConfigureAwait(false);
        List<WorkoutProgress> workouts = [];
        foreach (WorkoutSession session in completed)
        {
            workouts.Add((await _store.Sessions().Progress.FindAsync(session.Id, Cancel).ConfigureAwait(false))!);
        }

        return workouts;
    }

    private async Task<string> CalculatedAsync(WorkoutProgress workout)
    {
        IReadOnlyList<HeartRateEntry> ledger = await _store.Open().ReadAsync("check", unit => unit.ReadHeartRate(workout.Session.Id), Cancel).ConfigureAwait(false);
        return Values(HeartRateMetrics.Calculate(workout.Session, ledger, workout.Current?.Zones ?? ZoneSnapshot.NotConfigured, _clock.GetUtcNow()));
    }

    private static string Values(HeartRateSummary summary)
    {
        return string.Join(
            '|',
            summary.Eligible.Ticks,
            summary.Covered.Ticks,
            summary.CoveragePercent,
            summary.AverageBpm,
            summary.PeakBpm,
            summary.Zones.State,
            string.Join(',', summary.Zones.Durations.Select(static duration => duration.Ticks)),
            summary.Zones.OutOfRange.Ticks);
    }

    private async Task SeedNewestAsync(int count, SqliteWorkoutStore? store = null)
    {
        _ = await (store ?? _store.Open()).UpdateAsync("fixture", unit =>
        {
            for (int number = PerfWorkload.SessionCount - count; number < PerfWorkload.SessionCount; number++)
            {
                unit.Save(PerfWorkload.Session(number, s_seedDate));
                foreach (HeartRateEntry entry in PerfWorkload.Samples(number, s_seedDate))
                {
                    unit.AppendHeartRate(PerfWorkload.SessionId(number), entry);
                }
            }

            return true;
        }, Cancel).ConfigureAwait(false);
    }
}

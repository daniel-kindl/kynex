using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Kynex.Infrastructure.Benchmarks;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Benchmarks;

/// <summary>The PERF-001 data set (AC-039): its size, its fixed seed and its write into the store.</summary>
public sealed class PerfWorkloadTests : IDisposable
{
    private readonly TemporaryDatabase _database = new();

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public void Dispose()
    {
        _database.Dispose();
    }

    private SqliteWorkoutStore Open()
    {
        return SqliteWorkoutStore.Open(_database.Path, new CollectingLogger<SqliteWorkoutStore>());
    }

    [Fact]
    public void TheWorkloadHasTheSizeThatPerf001Asks()
    {
        WorkoutSession[] sessions = [.. Enumerable.Range(0, PerfWorkload.SessionCount).Select(PerfWorkload.Session)];

        Assert.Equal(1000, sessions.Length);
        Assert.True(sessions.Sum(static session => session.Activities.Sum(static activity => activity.Sets.Count)) >= 20_000);
        Assert.True(Enumerable.Range(0, PerfWorkload.SessionCount).Sum(static number => PerfWorkload.Samples(number).Count(static entry => entry.Kind == HeartRateEntryKind.Sample)) >= 250_000);
        Assert.All(sessions, static session => Assert.Equal(WorkoutSessionState.Completed, session.State));
        Assert.Equal(PerfWorkload.SessionCount, sessions.Select(static session => session.Id).Distinct().Count());
    }

    [Fact]
    public void TwoBuildsGiveTheSameData()
    {
        WorkoutSession first = PerfWorkload.Session(417);
        WorkoutSession second = PerfWorkload.Session(417);

        Assert.Equal(first.Id, second.Id);
        Assert.Equal(first.StartedAt, second.StartedAt);
        Assert.Equal(
            first.Activities.SelectMany(static activity => activity.Sets).Select(static set => (set.Id, set.Measurement, set.CompletedAt)),
            second.Activities.SelectMany(static activity => activity.Sets).Select(static set => (set.Id, set.Measurement, set.CompletedAt)));
        Assert.Equal(PerfWorkload.Samples(417), PerfWorkload.Samples(417));
    }

    [Fact]
    public async Task TheSeedWritesEachSessionSetAndSampleDurably()
    {
        await PerfWorkload.SeedAsync(Open(), 12, Cancel);

        Assert.Equal(12L, _database.Scalar("SELECT count(*) FROM workout_session WHERE state = 'completed'"));
        Assert.Equal(12L * PerfWorkload.SetsPerSession, _database.Scalar("SELECT count(*) FROM working_set"));
        Assert.Equal(12L * PerfWorkload.SamplesPerSession, _database.Scalar("SELECT count(*) FROM heart_rate_entry WHERE kind = 'sample'"));
    }
}

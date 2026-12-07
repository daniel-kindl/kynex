using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Infrastructure.Benchmarks;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Benchmarks;

/// <summary>The PERF-001 set save (AC-039): each trial changes a working set and waits for the durable commit.</summary>
public sealed class SetSaveBenchmarkTests : IDisposable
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
    public async Task EachTrialGivesOneTimeAfterTheCommit()
    {
        SqliteWorkoutStore store = Open();
        WorkoutSessionCommands commands = new(store, TimeProvider.System);

        TimeSpan?[] trials = [.. await SetSaveBenchmark.RunAsync(commands, 7, Cancel)];

        Assert.Equal(7, trials.Length);
        Assert.All(trials, static trial => Assert.True(trial > TimeSpan.Zero));
        Assert.Equal(SetSaveBenchmark.Measurement(6).Repetitions!.Count, _database.Scalar("SELECT repetitions FROM working_set"));
    }

    [Fact]
    public async Task TheBenchmarkLeavesNoOpenWorkout()
    {
        SqliteWorkoutStore store = Open();
        WorkoutSessionCommands commands = new(store, TimeProvider.System);

        _ = await SetSaveBenchmark.RunAsync(commands, 2, Cancel);

        Assert.Null(await store.FindOpenAsync(Cancel));
    }

    [Fact]
    public async Task AnOpenWorkoutStopsTheBenchmarkBeforeItChangesAnything()
    {
        SqliteWorkoutStore store = Open();
        WorkoutSessionCommands commands = new(store, TimeProvider.System);
        SessionCommandResult open = await commands.StartAsync(Cancel);

        _ = await Assert.ThrowsAsync<InvalidOperationException>(() => SetSaveBenchmark.RunAsync(commands, 2, Cancel));

        Assert.Equal(open.Session!.Id, (await store.FindOpenAsync(Cancel))!.Id);
    }
}

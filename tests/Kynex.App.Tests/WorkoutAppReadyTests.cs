using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests;

/// <summary>
/// PERF-001 on the app: it tells the host when Train has its data, so the host can report it as fully drawn,
/// and it times the screen transitions on the UI thread.
/// </summary>
public sealed class WorkoutAppReadyTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task ReadyOccursOnceAfterTrainHasItsData()
    {
        int count = 0;

        await Ui.RunAsync(async () =>
        {
            WorkoutApp app = new(_workspace.Services);
            await LaunchAsync(app, () => count++).ConfigureAwait(true);
        });

        Assert.Equal(1, count);
    }

    /// <summary>R20: the launch checks for an update once, after Train has its data.</summary>
    [Fact]
    public async Task TheLaunchChecksForAnUpdateOnce()
    {
        _workspace.Updates.Feed.Latest = UpdateFixtures.Release("v0.3.0");

        await Ui.RunAsync(async () =>
        {
            WorkoutApp app = new(_workspace.Services);
            await LaunchAsync(app, static () => { }).ConfigureAwait(true);
            for (int attempt = 0; attempt < 200 && _workspace.Updates.Feed.Calls == 0; attempt++)
            {
                await app.WhenLaunchCheckedAsync().ConfigureAwait(true);
                if (_workspace.Updates.Feed.Calls == 0)
                {
                    await Task.Delay(10, TestWorkspace.Cancel).ConfigureAwait(true);
                }
            }

            await app.WhenLaunchCheckedAsync().ConfigureAwait(true);
        });

        Assert.Equal(1, _workspace.Updates.Feed.Calls);
        Assert.Equal(Core.Updates.UpdatePhase.Available, _workspace.Services.Updates!.Status.Phase);
    }

    [Fact]
    public async Task TheAppTimesEachTransitionOnTheUiThread()
    {
        Guid workout = await _workspace.FinishedWorkoutAsync(sets: 1);
        IReadOnlyList<NavigationTrial> trials = [];

        await Ui.RunAsync(async () =>
        {
            WorkoutApp app = new(_workspace.Services);
            await LaunchAsync(app, static () => { }).ConfigureAwait(true);
            trials = await app.MeasureNavigationAsync(workout, 2, TestWorkspace.Cancel).ConfigureAwait(true);
        });

        Assert.Equal(10, trials.Count);
        Assert.All(trials, static trial => Assert.NotNull(trial.Duration));
    }

    private static Task LaunchAsync(WorkoutApp app, Action onReady)
    {
        TaskCompletionSource ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        app.Ready += (_, _) =>
        {
            onReady();
            _ = ready.TrySetResult();
        };
        app.Launch();
        return ready.Task.WaitAsync(TimeSpan.FromSeconds(30), TimeProvider.System, TestWorkspace.Cancel);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// The PERF-001 navigation timing (AC-039): each transition between Home, History, the detail, Progress and Workouts
/// runs the same number of times, a trial ends when the screen has its data and the UI settled, and a trial that does
/// not end in time is a failure.
/// </summary>
public sealed class NavigationBenchmarkTests : IDisposable
{
    private static readonly string[] Transitions =
        ["home-history", "history-detail", "detail-history", "history-progress", "progress-workouts", "workouts-home"];

    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task EachTransitionRunsTheSameNumberOfTimes()
    {
        Guid workout = await _workspace.FinishedWorkoutAsync(sets: 2);
        Navigator navigator = await StartAsync();

        IReadOnlyList<NavigationTrial> trials = await NavigationBenchmark.RunAsync(navigator, workout, 3, Settled, TimeSpan.FromSeconds(30), TestWorkspace.Cancel);

        Assert.Equal(Transitions.SelectMany(static transition => Enumerable.Repeat(transition, 3)).Order(StringComparer.Ordinal), trials.Select(static trial => trial.Transition).Order(StringComparer.Ordinal));
        Assert.All(trials, static trial => Assert.NotNull(trial.Duration));
        _ = Assert.IsType<HomeViewModel>(navigator.Current);
    }

    [Fact]
    public async Task ATrialEndsOnlyAfterTheUiSettled()
    {
        Guid workout = await _workspace.FinishedWorkoutAsync(sets: 1);
        Navigator navigator = await StartAsync();
        int settled = 0;

        IReadOnlyList<NavigationTrial> trials = await NavigationBenchmark.RunAsync(navigator, workout, 2, () =>
        {
            settled++;
            return Task.CompletedTask;
        }, TimeSpan.FromSeconds(30), TestWorkspace.Cancel);

        Assert.Equal(trials.Count, settled);
    }

    [Fact]
    public async Task ATrialThatDoesNotEndInTimeIsAFailureAndTheRunGoesOn()
    {
        Guid workout = await _workspace.FinishedWorkoutAsync(sets: 1);
        Navigator navigator = await StartAsync();
        TaskCompletionSource never = new();

        IReadOnlyList<NavigationTrial> trials = await NavigationBenchmark.RunAsync(navigator, workout, 1, () => never.Task, TimeSpan.FromMilliseconds(20), TestWorkspace.Cancel);

        Assert.Equal(Transitions.Length, trials.Count);
        Assert.All(trials, static trial => Assert.Null(trial.Duration));
    }

    [Fact]
    public async Task ADetailThatDoesNotOpenIsAFailure()
    {
        Navigator navigator = await StartAsync();

        IReadOnlyList<NavigationTrial> trials = await NavigationBenchmark.RunAsync(navigator, Guid.NewGuid(), 1, Settled, TimeSpan.FromSeconds(30), TestWorkspace.Cancel);

        Assert.Null(Assert.Single(trials, static trial => string.Equals(trial.Transition, "history-detail", StringComparison.Ordinal)).Duration);
    }

    [Fact]
    public async Task TheRunStartsOnHome()
    {
        Guid workout = await _workspace.FinishedWorkoutAsync(sets: 1);
        Navigator navigator = await StartAsync();
        await navigator.ShowTabAsync(Tab.Progress);

        IReadOnlyList<NavigationTrial> trials = await NavigationBenchmark.RunAsync(navigator, workout, 1, Settled, TimeSpan.FromSeconds(30), TestWorkspace.Cancel);

        Assert.Equal("home-history", trials[0].Transition);
        _ = Assert.NotNull(trials[0].Duration);
    }

    private static Task Settled()
    {
        return Task.CompletedTask;
    }

    private async Task<Navigator> StartAsync()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        return navigator;
    }
}

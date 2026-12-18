using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>R6 (UI): the rest strip says that the rest is over for 10 s, and then it hides.</summary>
public sealed class ActiveRestStripTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task TheRestCountsDownWhileTheStripShowsTheTime()
    {
        ActiveWorkoutViewModel active = await StartWithSetAsync();

        Assert.True(active.IsRestRunning);
        Assert.True(active.ShowsRest);
        Assert.False(active.ShowsRestOver);
    }

    [Fact]
    public async Task WhenTheTimeIsOverTheStripSaysRestOverForTenSecondsAndThenHides()
    {
        ActiveWorkoutViewModel active = await StartWithSetAsync();

        _workspace.Clock.Advance(TimeSpan.FromSeconds(91));
        active.Tick();
        Assert.True(active.IsRestOver);
        Assert.False(active.IsRestRunning);
        Assert.True(active.ShowsRestOver);
        Assert.True(active.ShowsRest);
        Assert.Equal("0:00", active.RestText);

        _workspace.Clock.Advance(TimeSpan.FromSeconds(8));
        active.Tick();
        Assert.True(active.ShowsRest);

        _workspace.Clock.Advance(TimeSpan.FromSeconds(2));
        active.Tick();
        Assert.False(active.ShowsRestOver);
        Assert.False(active.ShowsRest);
    }

    [Fact]
    public async Task ASkipHidesTheOverStateAtOnce()
    {
        ActiveWorkoutViewModel active = await StartWithSetAsync();
        _workspace.Clock.Advance(TimeSpan.FromSeconds(91));
        active.Tick();
        Assert.True(active.ShowsRestOver);

        await active.SkipRestCommand.ExecuteAsync();

        Assert.False(active.ShowsRestOver);
        Assert.False(active.ShowsRest);
    }

    [Fact]
    public async Task ANewSetAfterTheOverStateStartsARunningRest()
    {
        ActiveWorkoutViewModel active = await StartWithSetAsync();
        _workspace.Clock.Advance(TimeSpan.FromSeconds(95));
        active.Tick();
        Assert.True(active.ShowsRestOver);

        await active.CompleteSetCommand.ExecuteAsync();

        Assert.True(active.IsRestRunning);
        Assert.False(active.ShowsRestOver);
        Assert.True(active.ShowsRest);
    }

    [Fact]
    public async Task AScreenThatOpensLongAfterTheRestEndedShowsNoStrip()
    {
        ActiveWorkoutViewModel active = await StartWithSetAsync();
        _workspace.Clock.Advance(TimeSpan.FromMinutes(20));

        await active.ActivateAsync();
        active.Tick();

        Assert.True(active.IsRestOver);
        Assert.False(active.ShowsRest);
    }

    [Fact]
    public async Task AddingTimeToAnOverRestShowsTheRunningRestAgain()
    {
        ActiveWorkoutViewModel active = await StartWithSetAsync();
        _workspace.Clock.Advance(TimeSpan.FromSeconds(95));
        active.Tick();

        await active.AddRestCommand.ExecuteAsync();

        Assert.True(active.IsRestRunning);
        Assert.False(active.ShowsRestOver);
    }

    private async Task<ActiveWorkoutViewModel> StartWithSetAsync()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(false);
        active.Entry.WeightText = "100";
        active.Entry.RepsText = "5";
        await active.CompleteSetCommand.ExecuteAsync().ConfigureAwait(false);
        return active;
    }
}

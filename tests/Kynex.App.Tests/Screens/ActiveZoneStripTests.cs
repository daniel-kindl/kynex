using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>R15 (UI): the zone strip under the header of a strength workout and the cases in which it hides.</summary>
public sealed class ActiveZoneStripTests : IDisposable
{
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Polar H10 A1B2C3");
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task ALiveValueWithAZoneShowsTheZoneBar()
    {
        ActiveWorkoutViewModel active = await StartAsync(zones: true, sensor: true);
        await DriveAsync(active, 132);

        Assert.True(active.ShowsZoneStrip);
        Assert.True(active.ShowsZoneBar);
        Assert.False(active.ShowsZoneReason);
        Assert.True(active.Live.HasZone);
    }

    [Fact]
    public async Task APausedWorkoutHidesTheStrip()
    {
        ActiveWorkoutViewModel active = await StartAsync(zones: true, sensor: true);
        await DriveAsync(active, 132);

        await active.PauseCommand.ExecuteAsync();
        active.Tick();

        Assert.False(active.ShowsZoneStrip);
        await active.ResumeCommand.ExecuteAsync();
        await DriveAsync(active, 132);
        Assert.True(active.ShowsZoneStrip);
    }

    [Fact]
    public async Task ACardioActivityHidesTheStrip()
    {
        ActiveWorkoutViewModel active = await StartAsync(zones: true, sensor: true);
        await DriveAsync(active, 132);

        await active.AddCardioAsync(CardioType.IndoorCycling);
        active.Tick();

        Assert.False(active.ShowsZoneStrip);
    }

    [Fact]
    public async Task NoSensorHidesTheStrip()
    {
        ActiveWorkoutViewModel active = await StartAsync(zones: true, sensor: false);

        Assert.True(active.HeartRate.IsNoSensor);
        Assert.False(active.ShowsZoneStrip);
    }

    [Fact]
    public async Task ALiveValueWithoutConfiguredZonesHidesTheStrip()
    {
        ActiveWorkoutViewModel active = await StartAsync(zones: false, sensor: true);
        await DriveAsync(active, 132);

        Assert.True(active.HeartRate.IsLive);
        Assert.False(active.Live.HasZone);
        Assert.False(active.ShowsZoneStrip);
    }

    [Fact]
    public async Task AStaleValueShowsTheReasonAndNoCurrentZone()
    {
        ActiveWorkoutViewModel active = await StartAsync(zones: true, sensor: true);
        await DriveAsync(active, 132);
        _workspace.Clock.Advance(TimeSpan.FromSeconds(6));
        await _workspace.Services.HeartRate.TickAsync(TestWorkspace.Cancel);
        active.Tick();

        Assert.False(active.HeartRate.IsLive);
        Assert.True(active.ShowsZoneStrip);
        Assert.True(active.ShowsZoneReason);
        Assert.False(active.ShowsZoneBar);
        Assert.False(active.Live.HasZone);
    }

    [Fact]
    public async Task ADeniedPermissionShowsTheReason()
    {
        _workspace.HeartRateSource.Availability = HeartRateAvailability.PermissionDenied;
        ActiveWorkoutViewModel active = await StartAsync(zones: true, sensor: true);

        Assert.True(active.HeartRate.IsPermissionDenied);
        Assert.True(active.ShowsZoneReason);
    }

    private async Task<ActiveWorkoutViewModel> StartAsync(bool zones, bool sensor)
    {
        if (zones)
        {
            await _workspace.SaveMaximumAsync(190).ConfigureAwait(false);
        }

        if (sensor)
        {
            await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel).ConfigureAwait(false);
        }

        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(false);
        if (sensor && _workspace.HeartRateSource.Availability == HeartRateAvailability.Available)
        {
            await _workspace.ConnectAsync().ConfigureAwait(false);
        }

        active.Tick();
        return active;
    }

    private async Task DriveAsync(ActiveWorkoutViewModel active, byte bpm)
    {
        _workspace.HeartRateSource.LastAttempt.Notify(0x06, bpm);
        await _workspace.Services.HeartRate.WhenIdleAsync(TestWorkspace.Cancel).ConfigureAwait(false);
        active.Tick();
    }
}

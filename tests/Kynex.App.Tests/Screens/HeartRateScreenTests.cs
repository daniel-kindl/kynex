using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// R-014 to R-017 in the UI: the active workout records heart rate from the preferred sensor, the sensor screen finds,
/// selects and forgets a sensor, and a sensor problem never stops the workout.
/// </summary>
public sealed class HeartRateScreenTests : IDisposable
{
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");
    private static readonly HeartRateSensor s_watch = new("11:22:33:44:55:66", "Watch");

    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task TheActiveWorkoutRecordsHeartRateFromThePreferredSensorAndShowsTheLiveValue()
    {
        await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel);
        (ActiveWorkoutViewModel active, _) = await StartFreeAsync();

        await _workspace.ConnectAsync();
        _workspace.HeartRateSource.LastAttempt.Notify(0x06, 120);
        await _workspace.Services.HeartRate.WhenIdleAsync(TestWorkspace.Cancel);
        active.Tick();

        Assert.Equal(s_strap, _workspace.HeartRateSource.LastAttempt.Sensor);
        Assert.Equal("120 bpm", active.HeartRate.ValueText);
        Assert.Equal("From Strap", active.HeartRate.StatusText);
        Assert.Equal(120, (await LedgerAsync(active.SessionId))[^1].BeatsPerMinute);
    }

    [Fact]
    public async Task WithNoSensorTheWorkoutShowsUnavailableAndNoNumber()
    {
        (ActiveWorkoutViewModel active, _) = await StartFreeAsync();

        Assert.Equal("[HeartRateUnavailable]", active.HeartRate.ValueText);
        Assert.Equal("[NoSensor]", active.HeartRate.StatusText);
        Assert.Empty(_workspace.HeartRateSource.Attempts);
    }

    [Fact]
    public async Task TheActiveWorkoutShowsTheWorkoutNotificationAndFinishHidesIt()
    {
        (ActiveWorkoutViewModel active, _) = await StartFreeAsync();
        await _workspace.Services.Recording.WhenIdleAsync(TestWorkspace.Cancel);
        Assert.Equal(WorkoutSessionState.Active, _workspace.Notifications.Shown[^1]);

        await active.FinishCommand.ExecuteAsync();
        Assert.Equal(WorkoutSessionState.Active, _workspace.Notifications.Shown[^1]);
        await active.Confirmation!.ConfirmCommand.ExecuteAsync();
        await _workspace.Services.Recording.WhenIdleAsync(TestWorkspace.Cancel);

        Assert.Null(_workspace.Notifications.Shown[^1]);
        Assert.Null(_workspace.Services.Recording.SessionId);
    }

    [Fact]
    public async Task FinishStopsTheRecordingAndEndsTheLedger()
    {
        await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel);
        (ActiveWorkoutViewModel active, _) = await StartFreeAsync();
        await _workspace.ConnectAsync();
        await _workspace.Services.HeartRate.WhenIdleAsync(TestWorkspace.Cancel);

        await active.FinishCommand.ExecuteAsync();
        await active.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.Equal(HeartRateEntryKind.Stopped, (await LedgerAsync(active.SessionId))[^1].Kind);
        Assert.Equal(HeartRateStatus.Idle, _workspace.Services.HeartRate.State.Status);
        Assert.True(_workspace.HeartRateSource.LastAttempt.Disposed);
        Assert.Equal(WorkoutSessionState.Completed, (await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel))!.State);
    }

    [Fact]
    public async Task DiscardStopsTheRecording()
    {
        await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel);
        (ActiveWorkoutViewModel active, _) = await StartFreeAsync();

        await active.DiscardCommand.ExecuteAsync();
        await active.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.Equal(HeartRateEntryKind.Stopped, (await LedgerAsync(active.SessionId))[^1].Kind);
        Assert.Equal(HeartRateStatus.Idle, _workspace.Services.HeartRate.State.Status);
    }

    [Fact]
    public async Task AFinishThatTheStoreRefusesKeepsTheWorkoutAndRecordsAgain()
    {
        await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel);
        (ActiveWorkoutViewModel active, Navigator navigator) = await StartFreeAsync();
        await _workspace.ConnectAsync();
        _workspace.Sessions.FailUpdates = true;

        await active.FinishCommand.ExecuteAsync();
        await active.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.Same(active, navigator.Current);
        Assert.Equal("[StatusSaveFailed]", active.Status);
        Assert.Equal(HeartRateStatus.Connecting, _workspace.Services.HeartRate.State.Status);
        Assert.Equal(2, _workspace.HeartRateSource.Attempts.Count);
        Assert.Equal(WorkoutSessionState.Active, (await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel))!.State);
    }

    [Fact]
    public async Task ADiscardThatTheStoreRefusesKeepsTheWorkoutAndRecordsAgain()
    {
        await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel);
        (ActiveWorkoutViewModel active, Navigator navigator) = await StartFreeAsync();
        await _workspace.ConnectAsync();
        _workspace.Sessions.FailUpdates = true;

        await active.DiscardCommand.ExecuteAsync();
        await active.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.Same(active, navigator.Current);
        Assert.Equal(HeartRateStatus.Connecting, _workspace.Services.HeartRate.State.Status);
    }

    [Fact]
    public async Task AFinishOfAWorkoutThatIsAlreadyClosedDoesNotRecordAgain()
    {
        await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel);
        (ActiveWorkoutViewModel active, _) = await StartFreeAsync();
        await _workspace.ConnectAsync();
        Assert.Equal(SessionCommandOutcome.Applied, (await _workspace.Services.Sessions.CompleteAsync(active.SessionId, TestWorkspace.Cancel)).Outcome);

        await active.FinishCommand.ExecuteAsync();
        await active.Confirmation!.ConfirmCommand.ExecuteAsync();

        _ = Assert.Single(_workspace.HeartRateSource.Attempts);
        Assert.Equal(HeartRateStatus.Idle, _workspace.Services.HeartRate.State.Status);
        Assert.Equal(HeartRateEntryKind.Stopped, (await LedgerAsync(active.SessionId))[^1].Kind);
    }

    [Fact]
    public async Task TheWorkoutCardAsksForTheBluetoothPermissionWhenItIsDenied()
    {
        await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel);
        _workspace.HeartRateSource.Availability = HeartRateAvailability.PermissionDenied;
        (ActiveWorkoutViewModel active, _) = await StartFreeAsync();
        Assert.True(active.HeartRate.IsPermissionDenied);
        Assert.True(active.HeartRate.AllowBluetoothCommand.CanExecute(parameter: null));

        _workspace.Permission.Answer = () => _workspace.HeartRateSource.Availability = HeartRateAvailability.Available;
        await active.HeartRate.AllowBluetoothCommand.ExecuteAsync();

        Assert.Equal(1, _workspace.Permission.Requests);
        Assert.False(active.HeartRate.IsPermissionDenied);
        Assert.Equal(HeartRateStatus.Connecting, _workspace.Services.HeartRate.State.Status);
        Assert.False(active.HeartRate.AllowBluetoothCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task WithThePermissionDeniedTheWorkoutGoesOnAndShowsWhy()
    {
        await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel);
        _workspace.HeartRateSource.Availability = HeartRateAvailability.PermissionDenied;
        (ActiveWorkoutViewModel active, _) = await StartFreeAsync();
        await active.AddExerciseAsync(TestWorkspace.Squat);

        active.Entry.WeightText = "100";
        active.Entry.RepsText = "5";
        await active.CompleteSetCommand.ExecuteAsync();

        Assert.Null(active.Status);
        _ = Assert.Single(active.Activities[0].Sets);
        Assert.Equal("[HeartRateUnavailable]", active.HeartRate.ValueText);
        Assert.Equal("[HeartRatePermission]", active.HeartRate.StatusText);
    }

    [Fact]
    public async Task TheSensorScreenListsTheSensorsNearbyAndMarksThePreferredOne()
    {
        await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel);
        _workspace.HeartRateSource.Advertisers.AddRange([s_strap, s_watch]);
        (_, Navigator navigator) = await StartFreeAsync();
        SensorsViewModel sensors = await OpenSensorsAsync(navigator);

        Assert.Equal("Strap", sensors.PreferredName);
        Assert.Equal(["Strap", "Watch"], sensors.Found.Select(static item => item.Name), StringComparer.Ordinal);
        Assert.Equal([true, false], sensors.Found.Select(static item => item.IsPreferred));
        Assert.Equal(["Use Strap", "Use Watch"], sensors.Found.Select(static item => item.ActionName), StringComparer.Ordinal);
        Assert.False(sensors.IsSearching);
        Assert.False(sensors.HasNoneFound);
        Assert.True(sensors.HasPreferred);
        Assert.False(sensors.ShowsPreferredName);
        Assert.True(sensors.CanSearch);
    }

    [Fact]
    public async Task ASearchWithNoSensorSaysWhatToDo()
    {
        (_, Navigator navigator) = await StartFreeAsync();

        SensorsViewModel sensors = await OpenSensorsAsync(navigator);

        Assert.Empty(sensors.Found);
        Assert.True(sensors.HasNoneFound);
        Assert.Equal("[SensorNone]", sensors.PreferredName);
        Assert.False(sensors.ForgetCommand.CanExecute(parameter: null));
        Assert.False(sensors.HasPreferred);
        Assert.False(sensors.ShowsPreferredName);
    }

    [Fact]
    public async Task APreferredSensorThatIsNotNearbyShowsItsNameUnderTheList()
    {
        await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel);
        _workspace.HeartRateSource.Advertisers.Add(s_watch);
        (_, Navigator navigator) = await StartFreeAsync();

        SensorsViewModel sensors = await OpenSensorsAsync(navigator);

        Assert.True(sensors.HasPreferred);
        Assert.True(sensors.ShowsPreferredName);
        Assert.Equal("Strap", sensors.PreferredName);
        Assert.Equal([false], sensors.Found.Select(static item => item.IsPreferred));
    }

    [Fact]
    public async Task SelectingAnotherSensorDuringAWorkoutSwitchesTheSourceAndBackKeepsTheWorkout()
    {
        await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel);
        _workspace.HeartRateSource.Advertisers.AddRange([s_strap, s_watch]);
        (ActiveWorkoutViewModel active, Navigator navigator) = await StartFreeAsync();
        await _workspace.ConnectAsync();
        SensorsViewModel sensors = await OpenSensorsAsync(navigator);

        await sensors.Found.Single(static item => string.Equals(item.Name, "Watch", StringComparison.Ordinal)).SelectCommand.ExecuteAsync();

        Assert.Equal(s_watch, await _workspace.HeartRateStore.FindPreferredAsync(TestWorkspace.Cancel));
        Assert.Equal(s_watch, _workspace.HeartRateSource.LastAttempt.Sensor);
        Assert.Equal("Watch", sensors.PreferredName);
        Assert.Equal([false, true], sensors.Found.Select(static item => item.IsPreferred));
        Assert.Contains(await LedgerAsync(active.SessionId), static entry => entry.Kind == HeartRateEntryKind.SourceChanged && entry.Sensor == s_watch);

        Assert.True(await navigator.GoBackAsync());
        Assert.Same(active, navigator.Current);
    }

    [Fact]
    public async Task ForgetRemovesThePreferredSensorAndTheWorkoutGoesOnWithNoSensor()
    {
        await _workspace.HeartRateStore.SavePreferredAsync(s_strap, TestWorkspace.Cancel);
        (ActiveWorkoutViewModel active, Navigator navigator) = await StartFreeAsync();
        SensorsViewModel sensors = await OpenSensorsAsync(navigator);

        await sensors.ForgetCommand.ExecuteAsync();

        Assert.Null(await _workspace.HeartRateStore.FindPreferredAsync(TestWorkspace.Cancel));
        Assert.Equal("[SensorNone]", sensors.PreferredName);
        Assert.False(sensors.HasPreferred);
        _ = await navigator.GoBackAsync();
        active.Tick();
        Assert.Equal("[NoSensor]", active.HeartRate.StatusText);
    }

    [Fact]
    public async Task AllowBluetoothAsksForThePermissionOnlyWhenItIsDenied()
    {
        _workspace.HeartRateSource.Availability = HeartRateAvailability.PermissionDenied;
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator));
        await Assert.IsType<HomeViewModel>(navigator.Current).OpenSettingsCommand.ExecuteAsync();
        await Assert.IsType<SettingsViewModel>(navigator.Current).OpenSensorsCommand.ExecuteAsync();
        SensorsViewModel sensors = Assert.IsType<SensorsViewModel>(navigator.Current);
        Assert.True(sensors.IsPermissionDenied);
        Assert.Empty(sensors.Found);

        _workspace.HeartRateSource.Advertisers.Add(s_watch);
        _workspace.Permission.Answer = () => _workspace.HeartRateSource.Availability = HeartRateAvailability.Available;
        await sensors.AllowBluetoothCommand.ExecuteAsync();

        Assert.Equal(1, _workspace.Permission.Requests);
        Assert.False(sensors.IsPermissionDenied);
        Assert.Equal(["Watch"], sensors.Found.Select(static item => item.Name), StringComparer.Ordinal);
    }

    [Fact]
    public async Task TheSensorScreenFromHomeSavesThePreferredSensorWithNoRecording()
    {
        _workspace.HeartRateSource.Advertisers.Add(s_watch);
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator));
        await Assert.IsType<HomeViewModel>(navigator.Current).OpenSettingsCommand.ExecuteAsync();
        await Assert.IsType<SettingsViewModel>(navigator.Current).OpenSensorsCommand.ExecuteAsync();
        SensorsViewModel sensors = Assert.IsType<SensorsViewModel>(navigator.Current);
        await sensors.SearchCompletion.ConfigureAwait(true);

        await Assert.Single(sensors.Found).SelectCommand.ExecuteAsync();

        Assert.Equal(s_watch, await _workspace.HeartRateStore.FindPreferredAsync(TestWorkspace.Cancel));
        Assert.Empty(_workspace.HeartRateSource.Attempts);
        Assert.Equal("[HeartRateIdle]", sensors.HeartRate.StatusText);
    }

    private async Task<(ActiveWorkoutViewModel Active, Navigator Navigator)> StartFreeAsync()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        await Assert.IsType<HomeViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        return (Assert.IsType<ActiveWorkoutViewModel>(navigator.Current), navigator);
    }

    private static async Task<SensorsViewModel> OpenSensorsAsync(Navigator navigator)
    {
        await Assert.IsType<ActiveWorkoutViewModel>(navigator.Current).OpenSensorsCommand.ExecuteAsync().ConfigureAwait(false);
        SensorsViewModel sensors = Assert.IsType<SensorsViewModel>(navigator.Current);
        await sensors.SearchCompletion.ConfigureAwait(false);
        return sensors;
    }

    private Task<System.Collections.Generic.IReadOnlyList<HeartRateEntry>> LedgerAsync(Guid sessionId)
    {
        return _workspace.HeartRateStore.ReadAsync(sessionId, TestWorkspace.Cancel);
    }
}

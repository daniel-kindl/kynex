using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>R24: Settings, Training, Timer alerts picks Sound and vibration, Vibration or Off. The choice is saved and the cues read it at once.</summary>
public sealed class SettingsTimerAlertTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task SoundAndVibrationIsChosenUntilTheUserPicksAnother()
    {
        SettingsViewModel screen = await OpenAsync();

        Assert.True(screen.IsAlertSoundAndVibration);
        Assert.False(screen.IsAlertVibration);
        Assert.False(screen.IsAlertOff);
        Assert.Equal(TimerAlertMode.SoundAndVibration, _workspace.Services.TimerAlerts.Mode);
    }

    [Fact]
    public async Task EachChoiceIsSavedAndTheCuesReadItAtOnce()
    {
        SettingsViewModel screen = await OpenAsync();

        await screen.SelectAlertVibrationCommand.ExecuteAsync();
        Assert.True(screen.IsAlertVibration);
        Assert.False(screen.IsAlertSoundAndVibration);
        Assert.Equal(TimerAlertMode.Vibration, _workspace.Services.TimerAlerts.Mode);
        Assert.Equal(TimerAlertMode.Vibration, await _workspace.Services.Settings.GetTimerAlertAsync(TestWorkspace.Cancel));

        await screen.SelectAlertOffCommand.ExecuteAsync();
        Assert.True(screen.IsAlertOff);
        Assert.Equal(TimerAlertMode.Off, _workspace.Services.TimerAlerts.Mode);

        await screen.SelectAlertSoundAndVibrationCommand.ExecuteAsync();
        Assert.True(screen.IsAlertSoundAndVibration);
        Assert.Equal(TimerAlertMode.SoundAndVibration, _workspace.Services.TimerAlerts.Mode);
    }

    [Fact]
    public async Task TheChoiceShowsAfterARestart()
    {
        SettingsViewModel screen = await OpenAsync();
        await screen.SelectAlertOffCommand.ExecuteAsync();

        _workspace.Restart();
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(true);
        await TestWorkspace.ShowSettingsTabAsync(navigator).ConfigureAwait(true);

        Assert.True(Assert.IsType<SettingsViewModel>(navigator.Current).IsAlertOff);
        Assert.Equal(TimerAlertMode.Off, _workspace.Services.TimerAlerts.Mode);
    }

    [Fact]
    public async Task AFailedSaveKeepsTheChoiceAndTheCues()
    {
        SettingsViewModel screen = await OpenAsync();
        _workspace.Sessions.FailUpdates = true;

        await screen.SelectAlertOffCommand.ExecuteAsync();

        Assert.True(screen.IsAlertSoundAndVibration);
        Assert.False(screen.IsAlertOff);
        Assert.NotNull(screen.Status);
        Assert.Equal(TimerAlertMode.SoundAndVibration, _workspace.Services.TimerAlerts.Mode);
    }

    [Fact]
    public async Task TheAppLoadsTheSavedChoiceForTheCuesWithoutTheSettingsScreen()
    {
        await _workspace.Services.Settings.SetTimerAlertAsync(TimerAlertMode.Vibration, TestWorkspace.Cancel);
        _workspace.Restart();
        Assert.Equal(TimerAlertMode.SoundAndVibration, _workspace.Services.TimerAlerts.Mode);

        await _workspace.Services.LoadTimerAlertAsync();

        Assert.Equal(TimerAlertMode.Vibration, _workspace.Services.TimerAlerts.Mode);
    }

    [Fact]
    public async Task AFailedReadLeavesTheDefaultCues()
    {
        _ = _workspace.Sessions.FailedReads.Add("read-timer-alert");

        await _workspace.Services.LoadTimerAlertAsync();

        Assert.Equal(TimerAlertMode.SoundAndVibration, _workspace.Services.TimerAlerts.Mode);
    }

    private async Task<SettingsViewModel> OpenAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await TestWorkspace.ShowSettingsTabAsync(_navigator).ConfigureAwait(false);
        return Assert.IsType<SettingsViewModel>(_navigator.Current);
    }
}

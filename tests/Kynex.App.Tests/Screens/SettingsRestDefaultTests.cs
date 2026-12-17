using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>Settings, Training, Rest timer: the global rest default shows, steps by 15 seconds and applies to the next rest.</summary>
public sealed class SettingsRestDefaultTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task TheRowShowsTheShippedDefaultWhenNothingIsSaved()
    {
        SettingsViewModel screen = await OpenAsync();

        Assert.Equal("1:30", screen.RestText);
    }

    [Fact]
    public async Task EachStepChangesTheDefaultByFifteenSecondsAndSavesIt()
    {
        SettingsViewModel screen = await OpenAsync();

        await screen.IncreaseRestCommand.ExecuteAsync();
        Assert.Equal("1:45", screen.RestText);
        Assert.Equal(TimeSpan.FromSeconds(105), await _workspace.Services.Settings.GetRestDefaultAsync(TestWorkspace.Cancel));

        await screen.DecreaseRestCommand.ExecuteAsync();
        await screen.DecreaseRestCommand.ExecuteAsync();
        Assert.Equal("1:15", screen.RestText);
        Assert.Equal(TimeSpan.FromSeconds(75), await _workspace.Services.Settings.GetRestDefaultAsync(TestWorkspace.Cancel));
    }

    [Fact]
    public async Task TheDefaultStaysBetweenZeroAndTenMinutes()
    {
        SettingsViewModel screen = await OpenAsync();
        for (int step = 0; step < 50; step++)
        {
            await screen.IncreaseRestCommand.ExecuteAsync();
        }

        Assert.Equal("10:00", screen.RestText);
        Assert.False(screen.IncreaseRestCommand.CanExecute(parameter: null));
        for (int step = 0; step < 50; step++)
        {
            await screen.DecreaseRestCommand.ExecuteAsync();
        }

        Assert.Equal("0:00", screen.RestText);
        Assert.False(screen.DecreaseRestCommand.CanExecute(parameter: null));
        Assert.Equal(TimeSpan.Zero, await _workspace.Services.Settings.GetRestDefaultAsync(TestWorkspace.Cancel));
    }

    [Fact]
    public async Task ASavedDefaultShowsAfterARestartAndStartsTheNextRest()
    {
        SettingsViewModel screen = await OpenAsync();
        await screen.DecreaseRestCommand.ExecuteAsync();
        await screen.DecreaseRestCommand.ExecuteAsync();
        await screen.DecreaseRestCommand.ExecuteAsync();

        _workspace.Restart();
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(true);
        await TestWorkspace.ShowSettingsTabAsync(navigator).ConfigureAwait(true);
        Assert.Equal("0:45", Assert.IsType<SettingsViewModel>(navigator.Current).RestText);

        await navigator.ShowTabAsync(Tab.Train).ConfigureAwait(true);
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(true);
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        await active.AddExerciseAsync(TestWorkspace.Squat).ConfigureAwait(true);
        await active.Activities[0].SelectCommand.ExecuteAsync().ConfigureAwait(true);
        active.Entry.WeightText = "100";
        active.Entry.RepsText = "5";
        await active.CompleteSetCommand.ExecuteAsync().ConfigureAwait(true);

        Assert.True(active.HasRest);
        Assert.Equal("0:45", active.RestText);
    }

    private async Task<SettingsViewModel> OpenAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await TestWorkspace.ShowSettingsTabAsync(_navigator).ConfigureAwait(false);
        return Assert.IsType<SettingsViewModel>(_navigator.Current);
    }
}

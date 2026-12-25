using System.Collections.Generic;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>Standard Android back moves through the screens and never ends a workout.</summary>
public sealed class NavigatorTests : System.IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task TheAppStartsOnTrain()
    {
        Navigator navigator = await StartAsync();

        _ = Assert.IsType<TrainViewModel>(navigator.Current);
        Assert.True(navigator.Current.IsTopLevel);
        Assert.Equal(Tab.Train, navigator.SelectedTab);
    }

    [Fact]
    public async Task BackOnTrainLeavesTheApp()
    {
        Navigator navigator = await StartAsync();

        Assert.False(await navigator.GoBackAsync());
        _ = Assert.IsType<TrainViewModel>(navigator.Current);
    }

    [Fact]
    public async Task CanGoBackIsFalseOnlyOnTrainWithNothingOpen()
    {
        Navigator navigator = await StartAsync();
        Assert.False(navigator.CanGoBack);

        await navigator.ShowTabAsync(Tab.History);
        Assert.True(navigator.CanGoBack);

        await navigator.ShowTrainAsync();
        await Assert.IsType<TrainViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync();
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        Assert.True(navigator.CanGoBack);
        await active.OpenPickerCommand.ExecuteAsync();
        Assert.True(navigator.CanGoBack);
    }

    [Fact]
    public async Task TheWorkoutAppHandlesBackUntilTrain()
    {
        await Ui.RunAsync(async () =>
        {
            WorkoutApp app = new(_workspace.Services);
            await app.StartAsync().ConfigureAwait(true);
            Assert.False(app.HandleBack());
        }).ConfigureAwait(true);
    }

    [Fact]
    public async Task BackFromATabGoesToTrain()
    {
        Navigator navigator = await StartAsync();
        await navigator.ShowTabAsync(Tab.History);
        _ = Assert.IsType<HistoryViewModel>(navigator.Current);
        Assert.Equal(Tab.History, navigator.SelectedTab);

        Assert.True(await navigator.GoBackAsync());

        _ = Assert.IsType<TrainViewModel>(navigator.Current);
        Assert.Equal(Tab.Train, navigator.SelectedTab);
    }

    [Fact]
    public async Task SettingsIsATabWithTheBottomNavigationAndBackGoesToTrainThenLeaves()
    {
        Navigator navigator = await StartAsync();

        await navigator.ShowTabAsync(Tab.Settings);

        _ = Assert.IsType<SettingsViewModel>(navigator.Current);
        Assert.True(navigator.Current.IsTopLevel);
        Assert.Equal(Tab.Settings, navigator.SelectedTab);
        Assert.True(await navigator.GoBackAsync());
        _ = Assert.IsType<TrainViewModel>(navigator.Current);
        Assert.Equal(Tab.Train, navigator.SelectedTab);
        Assert.False(await navigator.GoBackAsync());
    }

    [Fact]
    public async Task BackFromAScreenThatSettingsOpensReturnsToSettingsOnTheSettingsTab()
    {
        Navigator navigator = await StartAsync();
        await navigator.ShowTabAsync(Tab.Settings);
        await navigator.ShowSensorsAsync();
        Assert.False(navigator.Current.IsTopLevel);

        Assert.True(await navigator.GoBackAsync());

        _ = Assert.IsType<SettingsViewModel>(navigator.Current);
        Assert.Equal(Tab.Settings, navigator.SelectedTab);
    }

    [Fact]
    public async Task ATabChangeDoesNotStackTabs()
    {
        Navigator navigator = await StartAsync();
        await navigator.ShowTabAsync(Tab.History);
        await navigator.ShowTabAsync(Tab.Settings);

        Assert.True(await navigator.GoBackAsync());

        _ = Assert.IsType<TrainViewModel>(navigator.Current);
    }

    [Fact]
    public async Task AScreenThatIsNotATabHidesTheBottomNavigation()
    {
        Navigator navigator = await StartAsync();
        System.Guid workout = await _workspace.FinishedWorkoutAsync(sets: 1);
        await navigator.ShowTabAsync(Tab.History);

        await navigator.ShowDetailAsync(workout);

        Assert.False(navigator.Current.IsTopLevel);
        Assert.True(await navigator.GoBackAsync());
        _ = Assert.IsType<HistoryViewModel>(navigator.Current);
    }

    [Fact]
    public async Task AScreenStartsItsReadBeforeItsViewIsBuilt()
    {
        Navigator navigator = await StartAsync();
        _workspace.Sessions.Reads.Clear();
        List<string[]> readsWhenShown = [];
        navigator.PropertyChanged += (_, e) =>
        {
            if (string.Equals(e.PropertyName, nameof(Navigator.Current), System.StringComparison.Ordinal))
            {
                readsWhenShown.Add([.. _workspace.Sessions.Reads]);
            }
        };

        await navigator.ShowTabAsync(Tab.History);

        Assert.Equal(["list-summaries"], Assert.Single(readsWhenShown));
    }

    private async Task<Navigator> StartAsync()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        return navigator;
    }
}

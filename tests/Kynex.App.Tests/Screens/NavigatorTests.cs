using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>AC-058: standard Android back moves through the screens and never ends a workout.</summary>
public sealed class NavigatorTests : System.IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task TheAppStartsOnHome()
    {
        Navigator navigator = await StartAsync();

        _ = Assert.IsType<HomeViewModel>(navigator.Current);
        Assert.True(navigator.Current.IsTopLevel);
        Assert.Equal(Tab.Home, navigator.SelectedTab);
    }

    [Fact]
    public async Task BackOnHomeLeavesTheApp()
    {
        Navigator navigator = await StartAsync();

        Assert.False(await navigator.GoBackAsync());
        _ = Assert.IsType<HomeViewModel>(navigator.Current);
    }

    [Fact]
    public async Task CanGoBackIsFalseOnlyOnHomeWithNothingOpen()
    {
        Navigator navigator = await StartAsync();
        Assert.False(navigator.CanGoBack);

        await navigator.ShowTabAsync(Tab.History);
        Assert.True(navigator.CanGoBack);

        await navigator.ShowHomeAsync();
        await Assert.IsType<HomeViewModel>(navigator.Current).StartFreeCommand.ExecuteAsync();
        ActiveWorkoutViewModel active = Assert.IsType<ActiveWorkoutViewModel>(navigator.Current);
        Assert.True(navigator.CanGoBack);
        await active.OpenPickerCommand.ExecuteAsync();
        Assert.True(navigator.CanGoBack);
    }

    [Fact]
    public async Task TheWorkoutAppHandlesBackUntilHome()
    {
        await Ui.RunAsync(async () =>
        {
            WorkoutApp app = new(_workspace.Services);
            await app.StartAsync().ConfigureAwait(true);
            Assert.False(app.HandleBack());
        }).ConfigureAwait(true);
    }

    [Fact]
    public async Task BackFromATabGoesToHome()
    {
        Navigator navigator = await StartAsync();
        await navigator.ShowTabAsync(Tab.History);
        _ = Assert.IsType<HistoryViewModel>(navigator.Current);
        Assert.Equal(Tab.History, navigator.SelectedTab);

        Assert.True(await navigator.GoBackAsync());

        _ = Assert.IsType<HomeViewModel>(navigator.Current);
        Assert.Equal(Tab.Home, navigator.SelectedTab);
    }

    [Fact]
    public async Task ATabChangeDoesNotStackTabs()
    {
        Navigator navigator = await StartAsync();
        await navigator.ShowTabAsync(Tab.History);
        await navigator.ShowTabAsync(Tab.Workouts);

        Assert.True(await navigator.GoBackAsync());

        _ = Assert.IsType<HomeViewModel>(navigator.Current);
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

    private async Task<Navigator> StartAsync()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        return navigator;
    }
}

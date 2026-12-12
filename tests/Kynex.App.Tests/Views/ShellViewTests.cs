using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.App.Views;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>AC-058: the bottom navigation is the same on each top-level screen and absent while a workout records.</summary>
public sealed class ShellViewTests : System.IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public Task EachTopLevelScreenHasTheSameBottomNavigation()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            foreach (Tab tab in new[] { Tab.Home, Tab.Workouts, Tab.Progress, Tab.History })
            {
                await navigator.ShowTabAsync(tab).ConfigureAwait(true);
                UiTree.Settle();

                TabStrip navigation = UiTree.Find<TabStrip>(window, UiTree.Text("NavigationLabel"));
                Assert.Equal((int)tab, navigation.SelectedIndex);
                _ = UiTree.Find<TabStripItem>(window, UiTree.Text("TabHome"));
                _ = UiTree.Find<TabStripItem>(window, UiTree.Text("TabWorkouts"));
                _ = UiTree.Find<TabStripItem>(window, UiTree.Text("TabProgress"));
                _ = UiTree.Find<TabStripItem>(window, UiTree.Text("TabHistory"));
            }
        });
    }

    [Fact]
    public Task ABottomNavigationItemShowsItsScreen()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            UiTree.Find<TabStrip>(window, UiTree.Text("NavigationLabel")).SelectedIndex = (int)Tab.History;
            await UiTree.WaitAsync().ConfigureAwait(true);
            _ = Assert.IsType<HistoryViewModel>(navigator.Current);
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("HistoryEmpty"));
        });
    }

    [Fact]
    public Task TheSelectedNavigationItemHasAPillAndABoldLabel()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(true);
            UiTree.Settle();

            foreach (TabStripItem item in UiTree.All<TabStripItem>(window))
            {
                Border pill = Assert.Single(UiTree.All<Border>(item), border => border.Classes.Contains("indicator"));
                TextBlock label = Assert.Single(UiTree.All<TextBlock>(item));
                bool selected = item.IsSelected;
                Assert.Equal(selected, pill.Background is ISolidColorBrush { Color.A: > 0 });
                Assert.Equal(selected ? FontWeight.SemiBold : FontWeight.Normal, label.FontWeight);
            }
        });
    }

    [Fact]
    public Task TheActiveWorkoutHasNoBottomNavigation()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout"))).ConfigureAwait(true);
            Assert.False(UiTree.Has<TabStrip>(window, UiTree.Text("NavigationLabel")));
        });
    }

    [Fact]
    public Task TheKeyboardResizesTheScreenSoThatTheBottomActionStaysAboveIt()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);

            KeyboardSpace space = Assert.Single(UiTree.All<KeyboardSpace>(window));
            Assert.Empty(UiTree.All<InputPaneAwareDecorator>(window));
            Assert.True(UiTree.Has<TabStrip>(space, UiTree.Text("NavigationLabel")));
        });
    }

    [Fact]
    public Task HomeFocusesItsFirstAction()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            Assert.Same(UiTree.Find<Button>(window, UiTree.Text("StartFreeWorkout")), window.FocusManager?.GetFocusedElement());
        });
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    public Task EachTopLevelScreenMeetsTheTargetRules(int tabIndex)
    {
        Tab tab = (Tab)tabIndex;
        return Ui.RunAsync(async () =>
        {
            System.Guid routineId = System.Guid.NewGuid();
            _ = await _workspace.Services.Routines.CreateAsync(routineId, "Upper body with a long routine name", TestWorkspace.Cancel).ConfigureAwait(true);
            _ = await _workspace.FinishedWorkoutAsync(sets: 2).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await navigator.ShowTabAsync(tab).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            Assert.Empty(TargetAudit.Run(window));
            UiTree.Capture(window, $"{tab}-320");
        });
    }
}

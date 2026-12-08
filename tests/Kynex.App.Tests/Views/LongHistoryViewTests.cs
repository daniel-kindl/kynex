using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Automation;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Infrastructure.Benchmarks;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-039 and AC-060 in a headless window: a long History builds only the rows on the screen, keeps its date headings and
/// puts focus back on the row of the workout that the user opened, also far down the list.
/// </summary>
public sealed class LongHistoryViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public Task ALongHistoryBuildsOnlyTheRowsOnScreenAndBackPutsFocusOnTheOpenedRow()
    {
        return Ui.RunAsync(async () =>
        {
            await PerfWorkload.SeedAsync(_workspace.Store, 300, DateOnly.FromDateTime(TestWorkspace.T0.UtcDateTime), TestWorkspace.Cancel).ConfigureAwait(true);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            await navigator.ShowTabAsync(Tab.History).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            HistoryViewModel history = Assert.IsType<HistoryViewModel>(navigator.Current);

            Assert.Equal(300, history.Workouts().Count);
            Assert.InRange(RowButtons(window).Count(), 1, 40);
            Assert.Equal(2, AutomationProperties.GetHeadingLevel(UiTree.All<TextBlock>(window).First(static block => block.DataContext is HistoryHeading)));

            HistoryItem far = history.Workouts()[200];
            await far.OpenCommand.ExecuteAsync().ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);
            _ = Assert.IsType<WorkoutDetailViewModel>(navigator.Current);
            Assert.True(await navigator.GoBackAsync().ConfigureAwait(true));
            await UiTree.WaitAsync().ConfigureAwait(true);

            Button focused = Assert.IsType<Button>(window.FocusManager?.GetFocusedElement());
            Assert.Equal(far.SessionId, Assert.IsType<HistoryItem>(focused.DataContext).SessionId);
            Assert.InRange(RowButtons(window).Count(), 1, 40);
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, "History-long-back");
        });
    }

    private static IEnumerable<Button> RowButtons(Window window)
    {
        return UiTree.All<Button>(window).Where(static button => button.DataContext is HistoryItem);
    }
}

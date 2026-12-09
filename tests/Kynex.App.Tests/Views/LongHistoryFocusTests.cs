using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Infrastructure.Benchmarks;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// AC-060: Tab and Shift+Tab reach each row of a long History list in order, also the rows that the list did not build
/// yet (issue #114).
/// </summary>
public sealed class LongHistoryFocusTests : IDisposable
{
    private const int WORKOUTS = 40;

    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public Task TabReachesEachRowInOrder()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, HistoryViewModel history) = await ShowAsync().ConfigureAwait(true);
            List<Guid> expected = [.. history.Workouts().Select(static item => item.SessionId)];
            Assert.True(RowButtons(window).First().Focus(NavigationMethod.Tab));

            List<Guid> reached = [FocusedRow(window)];
            for (int step = 1; step < expected.Count; step++)
            {
                Press(window, RawInputModifiers.None);
                reached.Add(FocusedRow(window));
            }

            Assert.Equal(expected, reached);
        });
    }

    [Fact]
    public Task ShiftTabReachesEachRowInOrderFromTheLastRow()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, HistoryViewModel history) = await ShowAsync().ConfigureAwait(true);
            List<Guid> expected = [.. history.Workouts().Select(static item => item.SessionId)];
            FocusLastRow(window, history);
            Assert.Equal(expected[^1], FocusedRow(window));
            List<Guid> reached = [FocusedRow(window)];
            for (int step = 1; step < expected.Count; step++)
            {
                Press(window, RawInputModifiers.Shift);
                reached.Add(FocusedRow(window));
            }

            reached.Reverse();
            Assert.Equal(expected, reached);
        });
    }

    [Fact]
    public Task TabLeavesTheListAtBothEndsAndComesBack()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, HistoryViewModel history) = await ShowAsync().ConfigureAwait(true);
            List<Guid> expected = [.. history.Workouts().Select(static item => item.SessionId)];

            // Shift+Tab from the first row leaves the list, and Tab comes back to the first row.
            Assert.True(RowButtons(window).First().Focus(NavigationMethod.Tab));
            Press(window, RawInputModifiers.Shift);
            Assert.Equal(Guid.Empty, FocusedRow(window));
            Press(window, RawInputModifiers.None);
            Assert.Equal(expected[0], FocusedRow(window));

            // Tab from the last row leaves the list, and Shift+Tab comes back to the last row.
            FocusLastRow(window, history);
            Press(window, RawInputModifiers.None);
            Assert.Equal(Guid.Empty, FocusedRow(window));
            Press(window, RawInputModifiers.Shift);
            Assert.Equal(expected[^1], FocusedRow(window));
        });
    }

    private static void FocusLastRow(Window window, HistoryViewModel history)
    {
        ItemsControl list = UiTree.All<ItemsControl>(window).First(static control => string.Equals(control.Name, "RowList", StringComparison.Ordinal));
        HistoryItem last = history.Workouts()[^1];
        list.ScrollIntoView(history.Rows.Count - 1 - history.Rows.Reverse().TakeWhile(static row => row is not HistoryItem).Count());
        UiTree.Settle();
        Button button = RowButtons(window).Single(button => ((HistoryItem)button.DataContext!).SessionId == last.SessionId);
        Assert.True(button.Focus(NavigationMethod.Tab));
    }

    private async Task<(Window Window, HistoryViewModel History)> ShowAsync()
    {
        await PerfWorkload.SeedAsync(_workspace.Store, WORKOUTS, DateOnly.FromDateTime(TestWorkspace.T0.UtcDateTime), TestWorkspace.Cancel).ConfigureAwait(true);
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
        await navigator.ShowTabAsync(Tab.History).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        HistoryViewModel history = Assert.IsType<HistoryViewModel>(navigator.Current);
        Assert.Equal(WORKOUTS, history.Workouts().Count);
        Assert.False(RowButtons(window).Skip(WORKOUTS - 1).Any(), "The list built each row, so the test proves nothing.");
        return (window, history);
    }

    private static Guid FocusedRow(Window window)
    {
        return window.FocusManager?.GetFocusedElement() is Button { DataContext: HistoryItem item } ? item.SessionId : Guid.Empty;
    }

    private static IEnumerable<Button> RowButtons(Window window)
    {
        return UiTree.All<Button>(window).Where(static button => button.DataContext is HistoryItem);
    }

    private static void Press(Window window, RawInputModifiers modifiers)
    {
        window.KeyPress(Key.Tab, modifiers, PhysicalKey.Tab, keySymbol: null);
        window.KeyRelease(Key.Tab, modifiers, PhysicalKey.Tab, keySymbol: null);
        UiTree.Settle();
    }
}

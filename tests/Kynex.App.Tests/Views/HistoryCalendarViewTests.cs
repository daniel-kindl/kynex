using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Media;
using Avalonia.VisualTree;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>R11 in a headless window: the calendar of History fits, names each day and keeps the focus.</summary>
public sealed class HistoryCalendarViewTests : IDisposable
{
    private static readonly string[] s_numberColors = ["TextPrimaryColor", "TextDisabledColor"];

    private readonly TestWorkspace _workspace = new();
    private TimeSpan _clockChange;

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    [InlineData(336, 640, 1)]
    [InlineData(UiTree.WIDE, 914, 1)]
    [InlineData(914, UiTree.WIDE, 1)]
    public Task TheCalendarMeetsTheTargetAndTextRules(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await ShowCalendarAsync(width, height, textScale).ConfigureAwait(true);
            Assert.Empty(UiTree.All<ToggleButton>(window).Where(IsCutOff).Select(UiTree.NameOf));

            Assert.False(UiTree.All<ItemsControl>(window).Any(static list => string.Equals(list.Name, "RowList", StringComparison.Ordinal)), "The list shows with the calendar.");
            Assert.Equal(["Saturday, December 5, 2026, 2 workouts", "Monday, December 21, 2026, 1 workout"], DayButtons(window).Select(UiTree.NameOf), StringComparer.Ordinal);
            Assert.All(Enumerable.Range(1, 31), day => Assert.True(HasDay(window, new DateOnly(2026, 12, day)), $"Day {day.ToString(CultureInfo.InvariantCulture)} has no name with its date and its number of workouts."));
            Assert.Equal([false, true], DayButtons(window).Select(static day => day.IsChecked));
            Assert.Equal(2, AutomationProperties.GetHeadingLevel(UiTree.Find<TextBlock>(window, "Monday, December 21, 2026")));

            // A day is 48 dp high. It is 48 dp wide too, except on a screen narrower than 336 dp, where 7 days leave 45 dp.
            double narrowest = width < 336 ? 45 : 48;
            Assert.All(DayButtons(window), day => Assert.True(day.Bounds.Width >= narrowest && day.Bounds.Height >= 48, string.Create(CultureInfo.InvariantCulture, $"A day is {day.Bounds.Width:F1} x {day.Bounds.Height:F1} dp.")));
            Assert.Empty(UiTree.All<Button>(window).Where(static button => button.DataContext is CalendarDay or HistoryCalendar && IsCutOff(button)).Select(UiTree.NameOf));
            IReadOnlyList<string> days = [.. DayButtons(window).Select(static day => $"ToggleButton \"{UiTree.NameOf(day)}\"")];
            Assert.DoesNotContain(TargetAudit.Run(window), finding => !days.Any(day => finding.StartsWith(day, StringComparison.Ordinal)));
            Assert.Empty(TargetAudit.LabelsNotInName(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"History-calendar-{width:F0}x{height:F0}-{textScale * 100:F0}"));
        });
    }

    [Fact]
    public Task ATapOnADayShowsItsWorkoutsAndBackFromTheDetailReturnsTheFocus()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, Navigator navigator) = await ShowCalendarAsync(UiTree.NARROW, 640, 1).ConfigureAwait(true);
            Assert.Equal(1, UiTree.All<Button>(window).Count(static button => button.DataContext is HistoryItem));

            await UiTree.ClickAsync(DayButtons(window)[0]).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.Equal([true, false], DayButtons(window).Select(static day => day.IsChecked));
            Button[] rows = [.. UiTree.All<Button>(window).Where(static button => button.DataContext is HistoryItem)];
            Assert.Equal(2, rows.Length);
            object? opened = rows[1].DataContext;
            await UiTree.ClickAsync(rows[1]).ConfigureAwait(true);
            _ = Assert.IsType<WorkoutDetailViewModel>(navigator.Current);

            Assert.True(await navigator.GoBackAsync().ConfigureAwait(true));
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.Same(opened, Assert.IsType<Button>(window.FocusManager?.GetFocusedElement()).DataContext);
            Assert.Equal([true, false], DayButtons(window).Select(static day => day.IsChecked));
        });
    }

    [Fact]
    public Task AWorkoutAfterTodayIsDimmedUntilItIsSelected()
    {
        return Ui.RunAsync(async () =>
        {
            // The clock of the device goes back to 12 December, so the workout on 21 December is after today.
            _clockChange = TimeSpan.FromDays(-10);
            (Window window, _) = await ShowCalendarAsync(UiTree.WIDE, 914, 1).ConfigureAwait(true);
            Assert.Equal(["TextPrimaryColor", "TextPrimaryColor"], DayButtons(window).Select(NumberColor), StringComparer.Ordinal);

            await UiTree.ClickAsync(DayButtons(window)[0]).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.Equal(["TextPrimaryColor", "TextDisabledColor"], DayButtons(window).Select(NumberColor), StringComparer.Ordinal);
        });
    }

    [Fact]
    public Task TheListComesBackWithEachWorkout()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await ShowCalendarAsync(UiTree.WIDE, 914, 1).ConfigureAwait(true);

            await UiTree.ClickAsync(UiTree.Find<ToggleButton>(window, UiTree.Text("HistoryList"))).ConfigureAwait(true);
            await UiTree.WaitAsync().ConfigureAwait(true);

            Assert.Empty(DayButtons(window));
            Assert.Equal(3, UiTree.All<Button>(window).Count(static button => button.DataContext is HistoryItem));
        });
    }

    /// <summary>Tells whether a parent that clips its content cuts off the left or the right side of a control.</summary>
    /// <param name="control">The control.</param>
    /// <returns>True when a part of the control does not show.</returns>
    private static bool IsCutOff(Control control)
    {
        return control.GetVisualAncestors().OfType<Control>().Any(parent =>
            parent.ClipToBounds
            && control.TranslatePoint(default, parent) is { } start
            && (start.X < -0.1 || start.X + control.Bounds.Width > parent.Bounds.Width + 0.1));
    }

    private static bool HasDay(Window window, DateOnly date)
    {
        string workouts = date.Day switch
        {
            5 => "2 workouts",
            21 => "1 workout",
            _ => "0 workouts",
        };
        string name = date.ToString("D", CultureInfo.GetCultureInfo("en-US")) + ", " + workouts;
        return date.Day is 5 or 21 ? UiTree.Has<ToggleButton>(window, name) : UiTree.Has<TextBlock>(window, name);
    }

    private static string NumberColor(ToggleButton day)
    {
        Color color = Assert.IsType<ISolidColorBrush>(UiTree.All<TextBlock>(day).Single().Foreground, exactMatch: false).Color;
        return s_numberColors.Single(key => Resources.Color(key) == color);
    }

    private static IReadOnlyList<ToggleButton> DayButtons(Window window)
    {
        return [.. UiTree.All<ToggleButton>(window).Where(static button => button.DataContext is CalendarDay)];
    }

    private async Task<(Window Window, Navigator Navigator)> ShowCalendarAsync(double width, double height, double textScale)
    {
        // Two workouts are on 5 December and one is on 21 December. Today is 22 December.
        _ = await _workspace.FinishedWorkoutAsync(sets: 1).ConfigureAwait(true);
        _workspace.Clock.Advance(TimeSpan.FromHours(2));
        _ = await _workspace.FinishedWorkoutAsync(sets: 2).ConfigureAwait(true);
        _workspace.Clock.Advance(TimeSpan.FromDays(16));
        _ = await _workspace.FinishedWorkoutAsync(sets: 3).ConfigureAwait(true);
        _workspace.Clock.Advance(TimeSpan.FromDays(1));
        _workspace.Clock.MoveWallClock(_clockChange);
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
        await navigator.ShowTabAsync(Tab.History).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.Find<ToggleButton>(window, UiTree.Text("HistoryCalendar"))).ConfigureAwait(true);
        await UiTree.WaitAsync().ConfigureAwait(true);
        return (window, navigator);
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Schedule;
using Xunit;

namespace Kynex.App.Tests.Views;

/// <summary>
/// UC-08, AC-022, AC-027, AC-056 and AC-060 in a headless window: the weekly schedule, its sheets and Home with a planned
/// routine meet the target rules, have accessible names, fit with the largest font and keep the focus in order.
/// </summary>
public sealed class ScheduleViewTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.WIDE, 914, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    [InlineData(UiTree.NARROW, 2600, 2)]
    public Task TheScheduleMeetsTheTargetRulesAndFits(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            Window window = await ShowScheduleAsync(width, height, textScale).ConfigureAwait(true);

            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("ScheduleTitle"));
            _ = UiTree.Find<Button>(window, UiTree.Text("Back"));
            _ = UiTree.Find<Button>(window, "Move Legs");
            _ = UiTree.Find<Button>(window, "Time of the reminder for Legs");
            _ = UiTree.Find<Button>(window, "Skip next Legs on 5 Dec");
            _ = UiTree.Find<Button>(window, "Remove Legs from Saturday");
            _ = UiTree.Find<Button>(window, "Add routine on Monday");
            Assert.True(UiTree.Find<CheckBox>(window, UiTree.Text("RemindersCheck")).IsChecked);
            _ = UiTree.Find<TextBlock>(window, "Reminder at 19:00");
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("RemindersBlocked"));
            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("RemindersAlarmRejected")));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Schedule-{width:F0}x{height:F0}-{textScale * 100:F0}"));
        });
    }

    [Theory]
    [InlineData("routines", 1)]
    [InlineData("routines", 2)]
    [InlineData("days", 1)]
    [InlineData("time", 1)]
    [InlineData("time", 2)]
    [InlineData("time-error", 1)]
    [InlineData("time-error", 2)]
    [InlineData("remove", 1)]
    [InlineData("remove", 2)]
    public Task TheSheetsAndTheQuestionMeetTheTargetRulesAndFit(string state, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            Window window = await ShowScheduleAsync(UiTree.NARROW, 640, textScale).ConfigureAwait(true);

            await OpenAsync(window, state).ConfigureAwait(true);

            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            Assert.False(UiTree.Has<CheckBox>(window, UiTree.Text("RemindersCheck")));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Schedule-{state}-{textScale * 100:F0}"));
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public Task HomeWithAPlannedRoutineMeetsTheTargetRulesAndFits(double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            _ = await _workspace.PlanAsync("Legs", DayOfWeek.Saturday, new TimeOnly(19, 0)).ConfigureAwait(true);
            (Window window, _) = await UiTree.ShowAppAsync(_workspace, UiTree.NARROW, 640, textScale).ConfigureAwait(true);

            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
            _ = UiTree.Find<TextBlock>(window, UiTree.Text("PlannedTodayTitle"));
            _ = UiTree.Find<TextBlock>(window, "Reminder at 19:00");
            _ = UiTree.Find<Button>(window, "Start Legs");
            _ = UiTree.Find<Button>(window, UiTree.Text("OpenSettings"));
            UiTree.Capture(window, string.Create(CultureInfo.InvariantCulture, $"Home-planned-{textScale * 100:F0}"));
        });
    }

    [Fact]
    public Task HomeWithNothingPlannedHasNoPlannedHeading()
    {
        return Ui.RunAsync(async () =>
        {
            (Window window, _) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);

            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("PlannedTodayTitle")));
            _ = UiTree.Find<Button>(window, UiTree.Text("OpenSettings"));
        });
    }

    [Fact]
    public Task TheScheduleFocusesBackAndTabFollowsTheVisualOrder()
    {
        return Ui.RunAsync(async () =>
        {
            Window window = await ShowScheduleAsync(UiTree.NARROW, 640, textScale: 1).ConfigureAwait(true);

            Assert.Same(UiTree.Find<Button>(window, UiTree.Text("Back")), window.FocusManager?.GetFocusedElement());
            string[] expected = [.. UiTree.All<Button>(window).Where(static button => button.Focusable && button.IsEffectivelyEnabled).Select(static button => UiTree.NameOf(button) ?? string.Empty)];
            List<string> order = [UiTree.NameOf((Control)window.FocusManager!.GetFocusedElement()!) ?? string.Empty];
            for (int step = 0; step < expected.Length + 4; step++)
            {
                window.KeyPress(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, keySymbol: null);
                window.KeyRelease(Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, keySymbol: null);
                UiTree.Settle();
                string name = UiTree.NameOf((Control)window.FocusManager!.GetFocusedElement()!) ?? string.Empty;
                if (string.Equals(name, order[0], StringComparison.Ordinal))
                {
                    break;
                }

                order.Add(name);
            }

            Assert.Equal(expected, order, StringComparer.Ordinal);
        });
    }

    [Fact]
    public Task EachSheetMovesTheFocusInAndBackBringsItBack()
    {
        return Ui.RunAsync(async () =>
        {
            Window window = await ShowScheduleAsync(UiTree.NARROW, 640, textScale: 1).ConfigureAwait(true);
            Button back = UiTree.Find<Button>(window, UiTree.Text("Back"));

            await OpenAsync(window, "routines").ConfigureAwait(true);
            Assert.Same(UiTree.Find<Button>(window, "Legs"), window.FocusManager?.GetFocusedElement());
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("ScheduleClose"))).ConfigureAwait(true);
            Assert.Same(back, window.FocusManager?.GetFocusedElement());

            await OpenAsync(window, "time").ConfigureAwait(true);
            Assert.Same(UiTree.Find<TextBox>(window, UiTree.Text("ScheduleTimeLabel")), window.FocusManager?.GetFocusedElement());
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("ScheduleClose"))).ConfigureAwait(true);
            Assert.Same(back, window.FocusManager?.GetFocusedElement());

            await OpenAsync(window, "remove").ConfigureAwait(true);
            Assert.Same(UiTree.Find<Button>(window, UiTree.Text("Cancel")), window.FocusManager?.GetFocusedElement());
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("Cancel"))).ConfigureAwait(true);
            Assert.Same(back, window.FocusManager?.GetFocusedElement());
        });
    }

    [Theory]
    [InlineData(UiTree.NARROW, 640, 1)]
    [InlineData(UiTree.NARROW, 640, 2)]
    [InlineData(UiTree.WIDE, 914, 1)]
    public Task ARejectedAlarmLineShowsAndMeetsTheTargetRulesAndFits(double width, double height, double textScale)
    {
        return Ui.RunAsync(async () =>
        {
            Window window = await ShowScheduleAsync(width, height, textScale, ReminderScheduleOutcome.Rejected).ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("RemindersAlarmRejected"));
            Assert.Empty(TargetAudit.Run(window));
            Assert.Empty(TargetAudit.ClippedText(window));
        });
    }

    [Fact]
    public Task TheTimeSheetShowsTheErrorForATextThatIsNotATimeAndSavesAValidTime()
    {
        return Ui.RunAsync(async () =>
        {
            Window window = await ShowScheduleAsync(UiTree.NARROW, 640, textScale: 1).ConfigureAwait(true);
            await OpenAsync(window, "time-error").ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, UiTree.Text("ScheduleTimeInvalid"));
            UiTree.Find<TextBox>(window, UiTree.Text("ScheduleTimeLabel")).Text = "06:45";
            await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("ScheduleSave"))).ConfigureAwait(true);

            _ = UiTree.Find<TextBlock>(window, "Reminder at 06:45");
            Assert.False(UiTree.Has<TextBlock>(window, UiTree.Text("ScheduleTimeInvalid")));
        });
    }

    private async Task<Window> ShowScheduleAsync(double width, double height, double textScale, ReminderScheduleOutcome alarm = ReminderScheduleOutcome.Exact)
    {
        _ = await _workspace.PlanAsync("Legs", DayOfWeek.Saturday, new TimeOnly(19, 0)).ConfigureAwait(true);
        _ = await _workspace.PlanAsync("Pull", DayOfWeek.Monday, time: null).ConfigureAwait(true);
        _workspace.Reminders.Access.NotificationsAllowed = false;
        _workspace.Reminders.Scheduler.Outcome = alarm;
        Assert.Equal(ScheduleCommandOutcome.Applied, await _workspace.Services.Schedule.SetRemindersEnabledAsync(enabled: true, TestWorkspace.Cancel).ConfigureAwait(true));
        (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace, width, height, textScale).ConfigureAwait(true);
        await UiTree.OpenSettingsAsync(window).ConfigureAwait(true);
        await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("OpenSchedule"))).ConfigureAwait(true);
        _ = Assert.IsType<ScheduleViewModel>(navigator.Current);
        await UiTree.WaitAsync().ConfigureAwait(true);
        return window;
    }

    private static async Task OpenAsync(Window window, string state)
    {
        switch (state)
        {
            case "routines":
                await UiTree.ClickAsync(UiTree.Find<Button>(window, "Add routine on Monday")).ConfigureAwait(true);
                break;
            case "days":
                await UiTree.ClickAsync(UiTree.Find<Button>(window, "Move Legs")).ConfigureAwait(true);
                break;
            case "time" or "time-error":
                await UiTree.ClickAsync(UiTree.Find<Button>(window, "Time of the reminder for Legs")).ConfigureAwait(true);
                if (string.Equals(state, "time-error", StringComparison.Ordinal))
                {
                    UiTree.Find<TextBox>(window, UiTree.Text("ScheduleTimeLabel")).Text = "25:00";
                    await UiTree.ClickAsync(UiTree.Find<Button>(window, UiTree.Text("ScheduleSave"))).ConfigureAwait(true);
                }

                break;
            default:
                await UiTree.ClickAsync(UiTree.Find<Button>(window, "Remove Legs from Saturday")).ConfigureAwait(true);
                break;
        }

        await UiTree.WaitAsync().ConfigureAwait(true);
    }
}

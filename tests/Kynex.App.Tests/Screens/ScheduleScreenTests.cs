using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Schedule;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// UC-08, AC-022 and AC-023 on the weekly schedule screen: the user plans routines on weekdays, moves, skips and removes
/// them without changing a routine or a workout, sets a reminder time, and turns the reminders on or off.
/// </summary>
public sealed class ScheduleScreenTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task TheScheduleShowsTheSevenWeekdaysFromTheFirstDayOfTheWeekWithNothingPlanned()
    {
        (_, ScheduleViewModel schedule) = await OpenAsync();

        Assert.Equal(["Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"], schedule.Days.Select(static day => day.Name), StringComparer.Ordinal);
        Assert.All(schedule.Days, static day => Assert.True(day.IsEmpty));
        Assert.False(schedule.RemindersOn);
        Assert.Equal("Reminders are off", schedule.RemindersStateText);
        Assert.Equal("Turn reminders on", schedule.RemindersToggleLabel);
    }

    [Fact]
    public async Task ARoutineChosenInTheSheetIsPlannedOnTheWeekdayWithNoReminder()
    {
        _ = await RoutineAsync("Legs");
        (_, ScheduleViewModel schedule) = await OpenAsync();

        await Day(schedule, DayOfWeek.Saturday).AddCommand.ExecuteAsync();

        Assert.True(schedule.Sheet.IsOpen);
        Assert.Equal("Choose a routine for Saturday", schedule.Sheet.Title);
        Assert.Equal("Legs", Assert.Single(schedule.Sheet.Choices).Name);
        await schedule.Sheet.Choices[0].SelectCommand.ExecuteAsync();

        Assert.False(schedule.Sheet.IsOpen);
        ScheduleItem item = Assert.Single(Day(schedule, DayOfWeek.Saturday).Items);
        Assert.Equal(("Legs", "No reminder", "Next: 12/5/2026", false), (item.Name, item.ReminderText, item.StateText, item.IsSkipped));
        Assert.False(Day(schedule, DayOfWeek.Saturday).IsEmpty);
        _ = Assert.Single((await _workspace.Services.Schedule.ReadAsync(TestWorkspace.Cancel)).Planned);
    }

    [Fact]
    public async Task TheSheetShowsAnEmptyStateWhenTheUserHasNoRoutine()
    {
        (_, ScheduleViewModel schedule) = await OpenAsync();

        await Day(schedule, DayOfWeek.Monday).AddCommand.ExecuteAsync();

        Assert.True(schedule.Sheet.IsOpen);
        Assert.False(schedule.Sheet.HasChoices);
        Assert.True(schedule.Sheet.CloseCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task APlannedRoutineOnTheSameWeekdayIsRefusedWithAReasonAndPlannedOnce()
    {
        _ = await RoutineAsync("Legs");
        (_, ScheduleViewModel schedule) = await OpenAsync();
        await PlanAsync(schedule, "Legs", DayOfWeek.Saturday);

        await PlanAsync(schedule, "Legs", DayOfWeek.Saturday);

        Assert.True(schedule.HasStatus);
        Assert.False(schedule.Sheet.IsOpen);
        _ = Assert.Single(Day(schedule, DayOfWeek.Saturday).Items);
    }

    [Fact]
    public async Task MovingAPlannedRoutineChangesOnlyItsWeekdayAndLeavesTheRoutinesAndTheHistory()
    {
        _ = await RoutineAsync("Legs");
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 1);
        (_, ScheduleViewModel schedule) = await OpenAsync();
        await PlanAsync(schedule, "Legs", DayOfWeek.Saturday);
        string routinesBefore = await RoutineSnapshotAsync();

        await Day(schedule, DayOfWeek.Saturday).Items[0].MoveCommand.ExecuteAsync();

        Assert.Equal("Move Legs to", schedule.Sheet.Title);
        Assert.Equal(6, schedule.Sheet.Choices.Count);
        Assert.DoesNotContain(schedule.Sheet.Choices, static choice => string.Equals(choice.Name, "Saturday", StringComparison.Ordinal));
        await schedule.Sheet.Choices.Single(static choice => string.Equals(choice.Name, "Monday", StringComparison.Ordinal)).SelectCommand.ExecuteAsync();

        Assert.True(Day(schedule, DayOfWeek.Saturday).IsEmpty);
        Assert.Equal("Legs", Assert.Single(Day(schedule, DayOfWeek.Monday).Items).Name);
        Assert.Equal(routinesBefore, await RoutineSnapshotAsync());
        Assert.Equal(sessionId, Assert.Single(await _workspace.Services.Sessions.ListCompletedAsync(TestWorkspace.Cancel)).Id);
    }

    [Fact]
    public async Task SkippingTheNextDateKeepsThePlanAndUndoingTheSkipBringsTheDateBack()
    {
        _ = await RoutineAsync("Legs");
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 1);
        _workspace.Clock.Advance(TimeSpan.FromDays(7));
        (_, ScheduleViewModel schedule) = await OpenAsync();
        await PlanAsync(schedule, "Legs", DayOfWeek.Saturday);
        string routinesBefore = await RoutineSnapshotAsync();
        ScheduleItem item = Day(schedule, DayOfWeek.Saturday).Items[0];
        Assert.Equal("Skip next", item.SkipLabel);

        await item.SkipCommand.ExecuteAsync();

        ScheduleItem skipped = Assert.Single(Day(schedule, DayOfWeek.Saturday).Items);
        Assert.Equal((true, "Skipped on 12/12/2026", "Undo skip"), (skipped.IsSkipped, skipped.StateText, skipped.SkipLabel));
        Assert.Equal(routinesBefore, await RoutineSnapshotAsync());
        Assert.Equal(sessionId, Assert.Single(await _workspace.Services.Sessions.ListCompletedAsync(TestWorkspace.Cancel)).Id);

        await skipped.SkipCommand.ExecuteAsync();

        ScheduleItem restored = Assert.Single(Day(schedule, DayOfWeek.Saturday).Items);
        Assert.Equal((false, "Next: 12/12/2026", "Skip next"), (restored.IsSkipped, restored.StateText, restored.SkipLabel));
    }

    [Fact]
    public async Task AWorkoutOnTheDateShowsThePlannedRoutineAsDone()
    {
        _ = await RoutineAsync("Legs");
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        (_, ScheduleViewModel schedule) = await OpenAsync();

        await PlanAsync(schedule, "Legs", DayOfWeek.Saturday);

        ScheduleItem item = Assert.Single(Day(schedule, DayOfWeek.Saturday).Items);
        Assert.Equal("Done on 12/5/2026", item.StateText);
        Assert.False(item.SkipCommand.CanExecute(parameter: null));
    }

    [Fact]
    public async Task TheTimeSheetRefusesATextThatIsNotATimeAndSavesAValidTime()
    {
        _ = await RoutineAsync("Legs");
        (_, ScheduleViewModel schedule) = await OpenAsync();
        await PlanAsync(schedule, "Legs", DayOfWeek.Saturday);
        await Day(schedule, DayOfWeek.Saturday).Items[0].TimeCommand.ExecuteAsync();
        Assert.True(schedule.Sheet.EditsTime);
        Assert.Equal("Reminder time of Legs", schedule.Sheet.Title);
        Assert.Equal(string.Empty, schedule.Sheet.TimeText);

        schedule.Sheet.TimeText = "25:00";
        await schedule.Sheet.SaveTimeCommand.ExecuteAsync();

        Assert.True(schedule.Sheet.IsOpen);
        Assert.True(schedule.Sheet.HasTimeError);
        Assert.Equal("No reminder", Day(schedule, DayOfWeek.Saturday).Items[0].ReminderText);

        schedule.Sheet.TimeText = "24:00";
        await schedule.Sheet.SaveTimeCommand.ExecuteAsync();

        Assert.True(schedule.Sheet.IsOpen);
        Assert.True(schedule.Sheet.HasTimeError);
        Assert.Equal("No reminder", Day(schedule, DayOfWeek.Saturday).Items[0].ReminderText);

        schedule.Sheet.TimeText = "18:30";
        await schedule.Sheet.SaveTimeCommand.ExecuteAsync();

        Assert.False(schedule.Sheet.IsOpen);
        Assert.False(schedule.Sheet.HasTimeError);
        Assert.Equal("Reminder at 18:30", Day(schedule, DayOfWeek.Saturday).Items[0].ReminderText);
    }

    [Fact]
    public async Task TheTimeSheetStartsWithTheSavedTimeAndClearsIt()
    {
        _ = await RoutineAsync("Legs");
        (_, ScheduleViewModel schedule) = await OpenAsync();
        await PlanAsync(schedule, "Legs", DayOfWeek.Saturday);
        await Day(schedule, DayOfWeek.Saturday).Items[0].TimeCommand.ExecuteAsync();
        schedule.Sheet.TimeText = "07:05";
        await schedule.Sheet.SaveTimeCommand.ExecuteAsync();

        await Day(schedule, DayOfWeek.Saturday).Items[0].TimeCommand.ExecuteAsync();
        Assert.Equal("07:05", schedule.Sheet.TimeText);
        await schedule.Sheet.ClearTimeCommand.ExecuteAsync();

        Assert.False(schedule.Sheet.IsOpen);
        Assert.Equal("No reminder", Day(schedule, DayOfWeek.Saturday).Items[0].ReminderText);
    }

    [Fact]
    public async Task RemovingAPlannedRoutineAsksFirstAndKeepsTheRoutine()
    {
        Guid routineId = await RoutineAsync("Legs");
        (_, ScheduleViewModel schedule) = await OpenAsync();
        await PlanAsync(schedule, "Legs", DayOfWeek.Saturday);

        await Day(schedule, DayOfWeek.Saturday).Items[0].RemoveCommand.ExecuteAsync();

        Confirmation question = Assert.IsType<Confirmation>(schedule.Confirmation);
        Assert.Equal("Remove Legs from the schedule?", question.Title);
        Assert.True(question.IsDestructive);
        await question.CancelCommand.ExecuteAsync();
        Assert.Null(schedule.Confirmation);
        _ = Assert.Single(Day(schedule, DayOfWeek.Saturday).Items);

        await Day(schedule, DayOfWeek.Saturday).Items[0].RemoveCommand.ExecuteAsync();
        await schedule.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.True(Day(schedule, DayOfWeek.Saturday).IsEmpty);
        Assert.Equal(routineId, Assert.Single(await _workspace.Services.Routines.ListAsync(TestWorkspace.Cancel)).Id);
    }

    [Fact]
    public async Task BackClosesTheSheetThenTheQuestionThenTheScreen()
    {
        _ = await RoutineAsync("Legs");
        (Navigator navigator, ScheduleViewModel schedule) = await OpenAsync();
        await PlanAsync(schedule, "Legs", DayOfWeek.Saturday);
        await Day(schedule, DayOfWeek.Saturday).AddCommand.ExecuteAsync();
        Assert.True(schedule.HasOverlay);

        Assert.True(await navigator.GoBackAsync());

        Assert.Same(schedule, navigator.Current);
        Assert.False(schedule.Sheet.IsOpen);
        await Day(schedule, DayOfWeek.Saturday).Items[0].RemoveCommand.ExecuteAsync();
        Assert.True(schedule.HasOverlay);

        Assert.True(await navigator.GoBackAsync());

        Assert.Same(schedule, navigator.Current);
        Assert.Null(schedule.Confirmation);
        Assert.False(schedule.HasOverlay);

        Assert.True(await navigator.GoBackAsync());

        _ = Assert.IsType<HomeViewModel>(navigator.Current);
    }

    [Fact]
    public async Task TurningTheRemindersOnAsksForTheNotificationPermissionAndSetsTheAlarm()
    {
        _ = await RoutineAsync("Legs");
        _workspace.Reminders.Access.NotificationsAllowed = false;
        _workspace.Reminders.Access.GrantOnRequest = true;
        (_, ScheduleViewModel schedule) = await OpenAsync();
        await PlanAsync(schedule, "Legs", DayOfWeek.Saturday);
        await Day(schedule, DayOfWeek.Saturday).Items[0].TimeCommand.ExecuteAsync();
        schedule.Sheet.TimeText = "19:00";
        await schedule.Sheet.SaveTimeCommand.ExecuteAsync();

        await schedule.ToggleRemindersCommand.ExecuteAsync();
        await _workspace.Services.Reminders.WhenIdleAsync(TestWorkspace.Cancel);

        Assert.True(schedule.RemindersOn);
        Assert.Equal(("Reminders are on", "Turn reminders off", false), (schedule.RemindersStateText, schedule.RemindersToggleLabel, schedule.NotificationsBlocked));
        Assert.Equal(1, _workspace.Reminders.Access.Requests);
        Assert.Equal(new DateTimeOffset(2026, 12, 5, 19, 0, 0, TimeSpan.Zero), _workspace.Reminders.Scheduler.Alarm!.Due);
    }

    [Fact]
    public async Task TurningTheRemindersOnWithoutTheNotificationPermissionKeepsThemOnAndTellsTheUser()
    {
        _workspace.Reminders.Access.NotificationsAllowed = false;
        (_, ScheduleViewModel schedule) = await OpenAsync();

        await schedule.ToggleRemindersCommand.ExecuteAsync();

        Assert.True(schedule.RemindersOn);
        Assert.True(schedule.NotificationsBlocked);
        Assert.Equal(1, _workspace.Reminders.Access.Requests);
    }

    [Fact]
    public async Task ARejectedAlarmShowsOneLineUntilALaterCheckSetsTheAlarm()
    {
        _ = await RoutineAsync("Legs");
        _workspace.Reminders.Scheduler.Outcome = ReminderScheduleOutcome.Rejected;
        (_, ScheduleViewModel schedule) = await OpenAsync();
        await PlanAsync(schedule, "Legs", DayOfWeek.Saturday);
        await Day(schedule, DayOfWeek.Saturday).Items[0].TimeCommand.ExecuteAsync();
        schedule.Sheet.TimeText = "19:00";
        await schedule.Sheet.SaveTimeCommand.ExecuteAsync();
        Assert.False(schedule.AlarmRejected);

        await schedule.ToggleRemindersCommand.ExecuteAsync();

        Assert.True(schedule.RemindersOn);
        Assert.True(schedule.AlarmRejected);
        Assert.Equal("The alarm of the next reminder was not set.", schedule.AlarmRejectedText);

        _workspace.Reminders.Scheduler.Outcome = ReminderScheduleOutcome.Exact;
        await _workspace.Services.Reminders.CheckAsync(ReminderTrigger.Launch, TestWorkspace.Cancel);
        await schedule.ActivateAsync();

        Assert.False(schedule.AlarmRejected);
        Assert.NotNull(_workspace.Reminders.Scheduler.Alarm);
    }

    [Fact]
    public async Task AnInexactAlarmShowsNoAlarmLineAndTurningTheRemindersOffClearsIt()
    {
        _ = await RoutineAsync("Legs");
        _workspace.Reminders.Scheduler.Outcome = ReminderScheduleOutcome.Rejected;
        (_, ScheduleViewModel schedule) = await OpenAsync();
        await PlanAsync(schedule, "Legs", DayOfWeek.Saturday);
        await Day(schedule, DayOfWeek.Saturday).Items[0].TimeCommand.ExecuteAsync();
        schedule.Sheet.TimeText = "19:00";
        await schedule.Sheet.SaveTimeCommand.ExecuteAsync();
        await schedule.ToggleRemindersCommand.ExecuteAsync();
        Assert.True(schedule.AlarmRejected);

        await schedule.ToggleRemindersCommand.ExecuteAsync();

        Assert.False(schedule.RemindersOn);
        Assert.False(schedule.AlarmRejected);

        _workspace.Reminders.Scheduler.Outcome = ReminderScheduleOutcome.Inexact;
        await schedule.ToggleRemindersCommand.ExecuteAsync();

        Assert.True(schedule.RemindersOn);
        Assert.False(schedule.AlarmRejected);
    }

    [Fact]
    public async Task TurningTheRemindersOnWhenNotificationsAreAllowedDoesNotAsk()
    {
        (_, ScheduleViewModel schedule) = await OpenAsync();

        await schedule.ToggleRemindersCommand.ExecuteAsync();

        Assert.True(schedule.RemindersOn);
        Assert.False(schedule.NotificationsBlocked);
        Assert.Equal(0, _workspace.Reminders.Access.Requests);
    }

    [Fact]
    public async Task TurningTheRemindersOffCancelsTheAlarm()
    {
        _ = await RoutineAsync("Legs");
        (_, ScheduleViewModel schedule) = await OpenAsync();
        await PlanAsync(schedule, "Legs", DayOfWeek.Saturday);
        await Day(schedule, DayOfWeek.Saturday).Items[0].TimeCommand.ExecuteAsync();
        schedule.Sheet.TimeText = "19:00";
        await schedule.Sheet.SaveTimeCommand.ExecuteAsync();
        await schedule.ToggleRemindersCommand.ExecuteAsync();
        await _workspace.Services.Reminders.WhenIdleAsync(TestWorkspace.Cancel);
        Assert.NotNull(_workspace.Reminders.Scheduler.Alarm);

        await schedule.ToggleRemindersCommand.ExecuteAsync();
        await _workspace.Services.Reminders.WhenIdleAsync(TestWorkspace.Cancel);

        Assert.False(schedule.RemindersOn);
        Assert.Null(_workspace.Reminders.Scheduler.Alarm);
    }

    [Fact]
    public async Task AStoreFailureOnAChangeShowsAStatusAndPlansNothing()
    {
        _ = await RoutineAsync("Legs");
        (_, ScheduleViewModel schedule) = await OpenAsync();
        await Day(schedule, DayOfWeek.Saturday).AddCommand.ExecuteAsync();
        _workspace.Sessions.FailUpdates = true;

        await schedule.Sheet.Choices[0].SelectCommand.ExecuteAsync();

        Assert.True(schedule.HasStatus);
        Assert.True(Day(schedule, DayOfWeek.Saturday).IsEmpty);
    }

    private static ScheduleDay Day(ScheduleViewModel schedule, DayOfWeek day)
    {
        return schedule.Days.Single(item => item.Day == day);
    }

    private static async Task PlanAsync(ScheduleViewModel schedule, string routine, DayOfWeek day)
    {
        await Day(schedule, day).AddCommand.ExecuteAsync().ConfigureAwait(false);
        await schedule.Sheet.Choices.Single(choice => string.Equals(choice.Name, routine, StringComparison.Ordinal)).SelectCommand.ExecuteAsync().ConfigureAwait(false);
    }

    private async Task<(Navigator Navigator, ScheduleViewModel Schedule)> OpenAsync()
    {
        Navigator navigator = new();
        await navigator.StartAsync(_workspace.Context(navigator)).ConfigureAwait(false);
        await navigator.ShowScheduleAsync().ConfigureAwait(false);
        return (navigator, Assert.IsType<ScheduleViewModel>(navigator.Current));
    }

    private async Task<Guid> RoutineAsync(string name)
    {
        Guid routineId = Guid.NewGuid();
        _ = await _workspace.Services.Routines.CreateAsync(routineId, name, TestWorkspace.Cancel).ConfigureAwait(false);
        _ = await _workspace.Services.Routines.AddActivityAsync(routineId, Guid.NewGuid(), TestWorkspace.Squat, TestWorkspace.Cancel).ConfigureAwait(false);
        return routineId;
    }

    private async Task<string> RoutineSnapshotAsync()
    {
        System.Collections.Generic.IReadOnlyList<Routine> routines = await _workspace.Services.Routines.ListAsync(TestWorkspace.Cancel).ConfigureAwait(false);
        return string.Join('|', routines.Select(static routine => $"{routine.Id}:{routine.Name}:{routine.Activities.Count}"));
    }
}

using System;
using System.Threading.Tasks;
using Kynex.App.Tests.Support;
using Kynex.Core.Schedule;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-023: the app checks the reminders each time it starts or comes to the front, so a restart, an update or a change
/// of the exact alarm access that the platform did not announce sets the alarm again.
/// </summary>
public sealed class WorkoutAppReminderTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task TheAppSetsTheAlarmForTheNextReminderWhenItChecksTheReminders()
    {
        await ArrangeAsync();
        _workspace.Reminders.Scheduler.Cancel();
        _workspace.Restart();

        WorkoutApp app = new(_workspace.Services);
        app.CheckReminders();
        await _workspace.Services.Reminders.WhenIdleAsync(TestWorkspace.Cancel);

        Assert.Equal(new DateOnly(2026, 12, 7), _workspace.Reminders.Scheduler.Alarm!.Date);
        Assert.Equal(ReminderScheduleOutcome.Exact, _workspace.Services.Reminders.LastScheduled);
    }

    [Fact]
    public async Task ARevokedExactAlarmAccessIsHandledWhenTheAppComesToTheFrontAgain()
    {
        await ArrangeAsync();
        WorkoutApp app = new(_workspace.Services);
        app.CheckReminders();
        await _workspace.Services.Reminders.WhenIdleAsync(TestWorkspace.Cancel);
        Assert.Equal(ReminderScheduleOutcome.Exact, _workspace.Services.Reminders.LastScheduled);

        // The platform cancels the alarms when the user takes the access back, and it sends no broadcast.
        _workspace.Reminders.Scheduler.Cancel();
        _workspace.Reminders.Scheduler.Outcome = ReminderScheduleOutcome.Inexact;
        app.CheckReminders();
        await _workspace.Services.Reminders.WhenIdleAsync(TestWorkspace.Cancel);

        Assert.Equal(new DateOnly(2026, 12, 7), _workspace.Reminders.Scheduler.Alarm!.Date);
        Assert.Equal(ReminderScheduleOutcome.Inexact, _workspace.Services.Reminders.LastScheduled);
    }

    private async Task ArrangeAsync()
    {
        Guid routineId = Guid.NewGuid();
        _ = await _workspace.Services.Routines.CreateAsync(routineId, "Legs", TestWorkspace.Cancel).ConfigureAwait(false);
        Guid assignmentId = Guid.NewGuid();
        Assert.Equal(ScheduleCommandOutcome.Applied, await _workspace.Services.Schedule.AssignAsync(assignmentId, routineId, DayOfWeek.Monday, TestWorkspace.Cancel).ConfigureAwait(false));
        Assert.Equal(ScheduleCommandOutcome.Applied, await _workspace.Services.Schedule.SetReminderTimeAsync(assignmentId, new TimeOnly(7, 30), TestWorkspace.Cancel).ConfigureAwait(false));
        Assert.Equal(ScheduleCommandOutcome.Applied, await _workspace.Services.Schedule.SetRemindersEnabledAsync(enabled: true, TestWorkspace.Cancel).ConfigureAwait(false));
        await _workspace.Services.Reminders.WhenIdleAsync(TestWorkspace.Cancel).ConfigureAwait(false);
    }
}

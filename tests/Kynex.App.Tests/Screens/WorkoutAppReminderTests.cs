using System;
using System.Threading.Tasks;
using Kynex.App.Tests.Support;
using Kynex.Core.Schedule;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>AC-023: the app checks the reminders when it starts, so a restart or an update sets the alarm again.</summary>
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
        Guid routineId = Guid.NewGuid();
        _ = await _workspace.Services.Routines.CreateAsync(routineId, "Legs", TestWorkspace.Cancel);
        Guid assignmentId = Guid.NewGuid();
        Assert.Equal(ScheduleCommandOutcome.Applied, await _workspace.Services.Schedule.AssignAsync(assignmentId, routineId, DayOfWeek.Monday, TestWorkspace.Cancel));
        Assert.Equal(ScheduleCommandOutcome.Applied, await _workspace.Services.Schedule.SetReminderTimeAsync(assignmentId, new TimeOnly(7, 30), TestWorkspace.Cancel));
        Assert.Equal(ScheduleCommandOutcome.Applied, await _workspace.Services.Schedule.SetRemindersEnabledAsync(enabled: true, TestWorkspace.Cancel));
        _workspace.Reminders.Scheduler.Cancel();
        _workspace.Restart();

        WorkoutApp app = new(_workspace.Services);
        app.CheckReminders();
        await _workspace.Services.Reminders.WhenIdleAsync(TestWorkspace.Cancel);

        Assert.Equal(new DateOnly(2026, 12, 7), _workspace.Reminders.Scheduler.Alarm!.Date);
    }
}

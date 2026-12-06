using System;
using System.Threading.Tasks;
using Kynex.Core.Schedule;
using Xunit;

namespace Kynex.App.Tests.Support;

/// <summary>Plans in the store of a <see cref="TestWorkspace"/>, as the weekly schedule screen does.</summary>
internal static class TestSchedule
{
    /// <summary>Creates a routine with one exercise and plans it on a weekday.</summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="name">The name of the routine.</param>
    /// <param name="day">The weekday.</param>
    /// <param name="time">The reminder time, or null for no reminder.</param>
    /// <returns>The identifier of the routine.</returns>
    public static async Task<Guid> PlanAsync(this TestWorkspace workspace, string name, DayOfWeek day, TimeOnly? time)
    {
        Guid routineId = Guid.NewGuid();
        _ = await workspace.Services.Routines.CreateAsync(routineId, name, TestWorkspace.Cancel).ConfigureAwait(false);
        _ = await workspace.Services.Routines.AddActivityAsync(routineId, Guid.NewGuid(), TestWorkspace.Squat, TestWorkspace.Cancel).ConfigureAwait(false);
        Guid assignmentId = Guid.NewGuid();
        Assert.Equal(ScheduleCommandOutcome.Applied, await workspace.Services.Schedule.AssignAsync(assignmentId, routineId, day, TestWorkspace.Cancel).ConfigureAwait(false));
        if (time is not null)
        {
            Assert.Equal(ScheduleCommandOutcome.Applied, await workspace.Services.Schedule.SetReminderTimeAsync(assignmentId, time, TestWorkspace.Cancel).ConfigureAwait(false));
        }

        return routineId;
    }
}

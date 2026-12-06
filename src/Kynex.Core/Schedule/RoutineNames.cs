using System;
using System.Collections.Generic;
using Kynex.Core.Training;

namespace Kynex.Core.Schedule;

/// <summary>Reads the names of the routines that a schedule plans.</summary>
internal static class RoutineNames
{
    /// <summary>Reads the current name of each routine that an assignment uses.</summary>
    /// <param name="unit">The store transaction.</param>
    /// <param name="schedule">The schedule.</param>
    /// <returns>The name of each routine that the store has, by routine identifier.</returns>
    public static Dictionary<Guid, string> Read(IRoutineUnit unit, WeeklySchedule schedule)
    {
        Dictionary<Guid, string> names = [];
        foreach (ScheduleAssignment assignment in schedule.Assignments)
        {
            if (unit.FindRoutine(assignment.RoutineId) is { } routine)
            {
                names[assignment.RoutineId] = routine.Name;
            }
        }

        return names;
    }
}

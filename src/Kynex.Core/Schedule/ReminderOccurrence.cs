using System;

namespace Kynex.Core.Schedule;

/// <summary>One planned occurrence with a reminder: the assignment, the date and the instant of the reminder.</summary>
/// <param name="AssignmentId">The assignment.</param>
/// <param name="RoutineId">The routine.</param>
/// <param name="RoutineName">The current name of the routine.</param>
/// <param name="Date">The local date of the occurrence.</param>
/// <param name="Due">The instant of the reminder: the reminder time on the local date, in the time zone of the plan.</param>
public sealed record ReminderOccurrence(Guid AssignmentId, Guid RoutineId, string RoutineName, DateOnly Date, DateTimeOffset Due)
{
    /// <summary>Gets the key of the occurrence.</summary>
    public OccurrenceKey Key => new(AssignmentId, Date);
}

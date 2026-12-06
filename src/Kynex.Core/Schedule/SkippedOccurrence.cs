using System;

namespace Kynex.Core.Schedule;

/// <summary>One planned occurrence that the user skipped. The assignment stays, and so do the routine and the workouts.</summary>
/// <param name="AssignmentId">The assignment.</param>
/// <param name="Date">The local date of the occurrence. Its weekday is the weekday of the assignment.</param>
public sealed record SkippedOccurrence(Guid AssignmentId, DateOnly Date);

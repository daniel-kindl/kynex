using System;

namespace Kynex.Core.Schedule;

/// <summary>Names one planned occurrence: an assignment on a local date.</summary>
/// <param name="AssignmentId">The assignment.</param>
/// <param name="Date">The local date of the occurrence.</param>
public sealed record OccurrenceKey(Guid AssignmentId, DateOnly Date);

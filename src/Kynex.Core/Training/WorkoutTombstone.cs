using System;

namespace Kynex.Core.Training;

/// <summary>
/// The record that a completed workout was deleted (R-013, BK-001, HC-001). A backup and a Health Connect sync use it
/// to delete the workout in their copy. It has no health data: only the identifier, the revision and the time.
/// </summary>
/// <param name="SessionId">The stable identifier of the deleted workout.</param>
/// <param name="Revision">The local revision of the deletion: one more than the last revision of the workout.</param>
/// <param name="DeletedAt">The UTC instant of the deletion.</param>
public sealed record WorkoutTombstone(Guid SessionId, long Revision, DateTimeOffset DeletedAt);

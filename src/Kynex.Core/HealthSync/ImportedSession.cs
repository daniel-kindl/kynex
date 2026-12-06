using System;

namespace Kynex.Core.HealthSync;

/// <summary>
/// The read-only projection of an exercise session of another app (R-032, HC-001). Its identity is the origin package,
/// the record type and the record ID, never its times. It is not a Kynex workout: Kynex shows it in the history with
/// its origin, and never edits, deletes or exports it. It keeps no title and no notes.
/// </summary>
/// <param name="OriginPackage">The package of the app that wrote the record.</param>
/// <param name="RecordId">The record ID that Health Connect gave the record.</param>
/// <param name="AppLabel">The name of the app at the time of the import, or null.</param>
/// <param name="Time">The start and the end.</param>
/// <param name="UtcOffset">The UTC offset of the local time at the start, or null.</param>
/// <param name="ExerciseType">The exercise type.</param>
/// <param name="LastModified">The time of the last change of the record in Health Connect.</param>
public sealed record ImportedSession(
    string OriginPackage,
    string RecordId,
    string? AppLabel,
    HealthInterval Time,
    TimeSpan? UtcOffset,
    HealthExerciseType ExerciseType,
    DateTimeOffset LastModified);

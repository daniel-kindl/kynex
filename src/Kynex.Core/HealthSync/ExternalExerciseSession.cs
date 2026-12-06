using System;

namespace Kynex.Core.HealthSync;

/// <summary>An exercise session that Health Connect returned from a read. It can come from any app, also from Kynex.</summary>
/// <param name="OriginPackage">The package of the app that wrote the record.</param>
/// <param name="RecordId">The record ID that Health Connect gave the record.</param>
/// <param name="ClientRecordId">The client record ID that the app gave the record, or null.</param>
/// <param name="AppLabel">The name of the app that wrote the record, or null when the device does not know it.</param>
/// <param name="Time">The start and the end.</param>
/// <param name="UtcOffset">The UTC offset of the local time at the start, or null.</param>
/// <param name="ExerciseType">The exercise type. A type that Kynex does not know is <see cref="HealthExerciseType.OtherWorkout"/>.</param>
/// <param name="LastModified">The time of the last change of the record in Health Connect.</param>
public sealed record ExternalExerciseSession(
    string OriginPackage,
    string RecordId,
    string? ClientRecordId,
    string? AppLabel,
    HealthInterval Time,
    TimeSpan? UtcOffset,
    HealthExerciseType ExerciseType,
    DateTimeOffset LastModified)
{
    /// <summary>Gives the read-only projection that Kynex keeps.</summary>
    /// <returns>The projection, with no client record ID.</returns>
    public ImportedSession ToProjection()
    {
        return new ImportedSession(OriginPackage, RecordId, AppLabel, Time, UtcOffset, ExerciseType, LastModified);
    }
}

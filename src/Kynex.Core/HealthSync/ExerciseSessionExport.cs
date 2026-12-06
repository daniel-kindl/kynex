using System;
using System.Collections.Generic;
using System.Linq;

namespace Kynex.Core.HealthSync;

/// <summary>
/// The exercise session record of one completed Kynex workout. It has no title, no notes, no exercise names and no
/// sets: the detail of the workout stays in Kynex.
/// </summary>
/// <param name="Key">The kind and the stable client record ID.</param>
/// <param name="Version">The client record version: the local revision of the workout.</param>
/// <param name="Start">The start of the workout.</param>
/// <param name="End">The end of the workout.</param>
/// <param name="UtcOffset">The UTC offset of the local time at the start, or null when the workout has none.</param>
/// <param name="ExerciseType">The exercise type.</param>
/// <param name="Pauses">The pauses of the workout, in order.</param>
public sealed record ExerciseSessionExport(
    OwnedRecordKey Key,
    long Version,
    DateTimeOffset Start,
    DateTimeOffset End,
    TimeSpan? UtcOffset,
    HealthExerciseType ExerciseType,
    IReadOnlyList<HealthInterval> Pauses) : OwnedHealthRecord(Key, Version)
{
    /// <summary>Compares the values, also each pause.</summary>
    /// <param name="other">The other record.</param>
    /// <returns>True when the records have equal values.</returns>
    public bool Equals(ExerciseSessionExport? other)
    {
        return other is not null
            && base.Equals(other)
            && Start == other.Start
            && End == other.End
            && UtcOffset == other.UtcOffset
            && ExerciseType == other.ExerciseType
            && Pauses.SequenceEqual(other.Pauses);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(base.GetHashCode(), Start, End, UtcOffset, ExerciseType, Pauses.Count);
    }
}

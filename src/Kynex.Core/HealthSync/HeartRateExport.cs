using System;
using System.Collections.Generic;
using System.Linq;

namespace Kynex.Core.HealthSync;

/// <summary>A heart rate record with a part of the valid heart rate samples of one completed Kynex workout.</summary>
/// <param name="Key">The kind and the stable client record ID.</param>
/// <param name="Version">The client record version: the local revision of the workout.</param>
/// <param name="Start">The time of the first sample.</param>
/// <param name="End">One second after the last sample, but not after the end of the workout.</param>
/// <param name="Samples">The samples, in ledger order.</param>
public sealed record HeartRateExport(
    OwnedRecordKey Key,
    long Version,
    DateTimeOffset Start,
    DateTimeOffset End,
    IReadOnlyList<HeartRatePoint> Samples) : OwnedHealthRecord(Key, Version)
{
    /// <summary>Compares the values, also each sample.</summary>
    /// <param name="other">The other record.</param>
    /// <returns>True when the records have equal values.</returns>
    public bool Equals(HeartRateExport? other)
    {
        return other is not null
            && base.Equals(other)
            && Start == other.Start
            && End == other.End
            && Samples.SequenceEqual(other.Samples);
    }

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        return HashCode.Combine(base.GetHashCode(), Start, End, Samples.Count);
    }
}

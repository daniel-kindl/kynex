using System;
using Kynex.Core.Training;

namespace Kynex.Core.Progress;

/// <summary>A personal record: the completed working set that holds the best value of its kind.</summary>
/// <param name="Kind">What the record compares.</param>
/// <param name="Repetitions">The rep count of a record for one rep count, or null.</param>
/// <param name="Measurement">The values of the set that holds the record.</param>
/// <param name="SessionId">The workout of the set.</param>
/// <param name="SetId">The set.</param>
/// <param name="CompletedAt">The completion time of the set.</param>
public sealed record StrengthRecord(RecordKind Kind, int? Repetitions, SetMeasurement Measurement, Guid SessionId, Guid SetId, DateTimeOffset CompletedAt);

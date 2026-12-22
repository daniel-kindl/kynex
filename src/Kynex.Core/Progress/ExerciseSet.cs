using System;
using Kynex.Core.Training;

namespace Kynex.Core.Progress;

/// <summary>A working set of one exercise in a completed workout.</summary>
/// <param name="SessionId">The workout.</param>
/// <param name="StartedAt">The start of the workout.</param>
/// <param name="UtcOffset">The UTC offset of the start, or null when the store kept none.</param>
/// <param name="Measurement">The values of the set.</param>
public sealed record ExerciseSet(Guid SessionId, DateTimeOffset StartedAt, TimeSpan? UtcOffset, SetMeasurement Measurement);

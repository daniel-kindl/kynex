using System;

namespace Kynex.Core.Progress;

/// <summary>The value of a metric of one exercise or one cardio type in one completed workout.</summary>
/// <param name="SessionId">The workout.</param>
/// <param name="StartedAt">The start of the workout.</param>
/// <param name="UtcOffset">The UTC offset of the start, or null when the store kept none.</param>
/// <param name="Value">The value in the canonical unit of the metric: kilograms, kilograms × reps, reps, seconds, metres, seconds for one kilometre or bpm.</param>
public sealed record ExercisePoint(Guid SessionId, DateTimeOffset StartedAt, TimeSpan? UtcOffset, decimal Value);

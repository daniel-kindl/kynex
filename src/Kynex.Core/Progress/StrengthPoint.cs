using System;

namespace Kynex.Core.Progress;

/// <summary>The value of one exercise in one completed workout.</summary>
/// <param name="SessionId">The workout.</param>
/// <param name="StartedAt">The start of the workout, with the offset of its start.</param>
/// <param name="Measure">What the value is.</param>
/// <param name="Value">The value in the canonical unit of the measure.</param>
public sealed record StrengthPoint(Guid SessionId, DateTimeOffset StartedAt, StrengthMeasure Measure, decimal Value);

using System;

namespace Kynex.Core.Progress;

/// <summary>A covered interval of a workout (HR-001): one valid sample and the time that it covers.</summary>
/// <param name="Start">The start of the interval.</param>
/// <param name="End">The end of the interval, after the start.</param>
/// <param name="BeatsPerMinute">The heart rate of the sample.</param>
public sealed record HeartRatePoint(DateTimeOffset Start, DateTimeOffset End, int BeatsPerMinute);

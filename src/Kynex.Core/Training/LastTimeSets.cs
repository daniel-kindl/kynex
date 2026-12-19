using System;
using System.Collections.Generic;

namespace Kynex.Core.Training;

/// <summary>The working sets of an exercise in the newest completed workout that has them (R5), and when it started.</summary>
/// <param name="StartedUtc">The start of the workout: the start of its first active period.</param>
/// <param name="Sets">The values of the working sets, in set order. A warm-up set is left out.</param>
public sealed record LastTimeSets(DateTimeOffset StartedUtc, IReadOnlyList<SetMeasurement> Sets);

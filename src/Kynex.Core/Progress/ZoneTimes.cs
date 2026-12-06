using System;
using System.Collections.Generic;

namespace Kynex.Core.Progress;

/// <summary>The covered time in each heart rate zone of one workout (HR-001 step 5).</summary>
/// <param name="State">Whether the times have values.</param>
/// <param name="Durations">The time in zones 1 to 5. Each is zero unless the state is <see cref="ZoneState.Calculated"/>.</param>
/// <param name="OutOfRange">The covered time below zone 1 or above the top of zone 5. It counts as coverage, not as zone time.</param>
public sealed record ZoneTimes(ZoneState State, IReadOnlyList<TimeSpan> Durations, TimeSpan OutOfRange);

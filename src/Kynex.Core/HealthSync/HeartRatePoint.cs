using System;
using System.Runtime.InteropServices;

namespace Kynex.Core.HealthSync;

/// <summary>One heart rate sample in a Health Connect heart rate record.</summary>
/// <param name="Time">The phone receipt time of the sample.</param>
/// <param name="BeatsPerMinute">The heart rate, from 1 to 300 bpm.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct HeartRatePoint(DateTimeOffset Time, int BeatsPerMinute);

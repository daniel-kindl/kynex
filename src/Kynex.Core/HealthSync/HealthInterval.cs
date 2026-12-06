using System;
using System.Runtime.InteropServices;

namespace Kynex.Core.HealthSync;

/// <summary>A time interval in a Health Connect record, from its start up to its end.</summary>
/// <param name="Start">The start.</param>
/// <param name="End">The end. It is after the start.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct HealthInterval(DateTimeOffset Start, DateTimeOffset End);

using System;
using System.Runtime.InteropServices;

namespace Kynex.Core.Training;

/// <summary>One period in which a workout session was active.</summary>
/// <param name="Start">The UTC instant when the period started.</param>
/// <param name="End">The UTC instant when the period ended, or null while the period continues.</param>
[StructLayout(LayoutKind.Auto)]
public readonly record struct ActivePeriod(DateTimeOffset Start, DateTimeOffset? End);

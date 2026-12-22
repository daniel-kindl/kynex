using System;

namespace Kynex.App.Views;

/// <summary>The value of one workout in an exercise chart.</summary>
/// <param name="At">The start of the workout.</param>
/// <param name="Value">The value in the display unit.</param>
public sealed record ExerciseChartPoint(DateTimeOffset At, double Value);

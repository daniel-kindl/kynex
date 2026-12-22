namespace Kynex.App.Views;

/// <summary>A labeled value on the value axis of an exercise chart.</summary>
/// <param name="Value">The value.</param>
/// <param name="Text">The label.</param>
public sealed record ExerciseChartTick(double Value, string Text);

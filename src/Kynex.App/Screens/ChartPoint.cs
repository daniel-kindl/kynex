namespace Kynex.App.Screens;

/// <summary>The value of one workout for a progress chart.</summary>
/// <param name="Date">The date of the workout, as text.</param>
/// <param name="Value">The value, or null when the workout has no value.</param>
internal sealed record ChartPoint(string Date, decimal? Value);

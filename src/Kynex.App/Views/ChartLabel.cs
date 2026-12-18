using System;

namespace Kynex.App.Views;

/// <summary>A label on the time axis of a chart.</summary>
/// <param name="At">The time of the label.</param>
/// <param name="Text">The text.</param>
public sealed record ChartLabel(DateTimeOffset At, string Text);

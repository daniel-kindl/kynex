namespace Kynex.App.Screens;

/// <summary>One bar of a progress chart: one workout.</summary>
/// <param name="Label">The date of the workout.</param>
/// <param name="ValueText">The value with no unit, or the no value text.</param>
/// <param name="Height">The height of the bar in dp. A missing value has no bar.</param>
/// <param name="IsMissing">True when the workout has no value.</param>
/// <param name="Name">The accessible name: the date and the value.</param>
internal sealed record ChartBar(string Label, string ValueText, double Height, bool IsMissing, string Name)
{
    /// <summary>Gets a value indicating whether the workout has a value.</summary>
    public bool HasValue => !IsMissing;
}

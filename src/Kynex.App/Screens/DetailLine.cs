namespace Kynex.App.Screens;

/// <summary>A line of a label and its value: a set, a cardio value or a line of the overview.</summary>
/// <param name="Label">For example "Set 1" or "Distance". With an icon, it is the accessible name of the icon.</param>
/// <param name="Value">For example "100 kg × 5", or the absent text.</param>
/// <param name="IconKey">The key of the icon that the line shows in place of the label, or null to show the label.</param>
internal sealed record DetailLine(string Label, string Value, string? IconKey = null)
{
    /// <summary>Gets a value indicating whether the line shows an icon in place of the label.</summary>
    public bool HasIcon => IconKey is not null;

    /// <summary>Gets the accessible name of the value when an icon replaces the label: the label and the value. Else null, and the value is its own name.</summary>
    public string? AccessibleName => IconKey is null ? null : Label + " " + Value;
}

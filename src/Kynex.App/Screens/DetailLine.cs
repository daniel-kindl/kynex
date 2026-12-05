namespace Kynex.App.Screens;

/// <summary>A line of a finished activity: a set, or a cardio value.</summary>
/// <param name="Label">For example "Set 1" or "Distance".</param>
/// <param name="Value">For example "100 kg × 5", or the absent text.</param>
internal sealed record DetailLine(string Label, string Value);

namespace Kynex.App.Screens;

/// <summary>The time in one heart rate zone of a workout, and its share of the covered time.</summary>
/// <param name="Label">The zone name, or the text for the time outside the zones.</param>
/// <param name="Value">The time.</param>
/// <param name="ShareText">The share as text.</param>
/// <param name="Share">The share in percent, from 0 to 100.</param>
/// <param name="Level">The zone from 1 to 5, or 0 for the time outside the zones.</param>
internal sealed record ZoneShare(string Label, string Value, string ShareText, double Share, int Level);

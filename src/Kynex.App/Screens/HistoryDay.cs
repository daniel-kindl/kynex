using System.Collections.Generic;

namespace Kynex.App.Screens;

/// <summary>The finished workouts and the sessions of other apps of one local date in History.</summary>
/// <param name="Heading">The date, as a heading.</param>
/// <param name="Workouts">The workouts of the date, the newest start first.</param>
/// <param name="Imported">The sessions of other apps of the date, the newest start first.</param>
internal sealed record HistoryDay(string Heading, IReadOnlyList<HistoryItem> Workouts, IReadOnlyList<ImportedHistoryItem> Imported)
{
    /// <summary>Gets a value indicating whether the date has a session of another app.</summary>
    public bool HasImported => Imported.Count > 0;
}

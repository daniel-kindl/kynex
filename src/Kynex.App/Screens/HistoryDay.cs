using System.Collections.Generic;

namespace Kynex.App.Screens;

/// <summary>The finished workouts of one local date in History.</summary>
/// <param name="Heading">The date, as a heading.</param>
/// <param name="Workouts">The workouts of the date, the newest start first.</param>
internal sealed record HistoryDay(string Heading, IReadOnlyList<HistoryItem> Workouts);

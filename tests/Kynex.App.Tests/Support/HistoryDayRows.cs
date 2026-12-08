using System.Collections.Generic;
using Kynex.App.Screens;

namespace Kynex.App.Tests.Support;

/// <summary>The rows of one date in History.</summary>
/// <param name="Heading">The date heading.</param>
/// <param name="Workouts">The workout rows under the heading.</param>
/// <param name="Imported">The rows of the sessions of other apps under the heading.</param>
internal sealed record HistoryDayRows(string Heading, IReadOnlyList<HistoryItem> Workouts, IReadOnlyList<ImportedHistoryItem> Imported);

using System.Collections.Generic;
using System.Linq;
using Kynex.App.Screens;

namespace Kynex.App.Tests.Support;

/// <summary>Reads the rows of History in the order that they show.</summary>
internal static class HistoryItems
{
    /// <summary>Gets each row of each date of History, the newest first.</summary>
    /// <param name="history">The History screen.</param>
    /// <returns>The rows.</returns>
    public static IReadOnlyList<HistoryItem> Workouts(this HistoryViewModel history)
    {
        return [.. history.Days.SelectMany(static day => day.Workouts)];
    }
}

using System.Collections.Generic;
using System.Linq;
using Kynex.App.Screens;

namespace Kynex.App.Tests.Support;

/// <summary>Reads the rows of History in the order that they show.</summary>
internal static class HistoryItems
{
    /// <summary>Gets each workout row of History, the newest first.</summary>
    /// <param name="history">The History screen.</param>
    /// <returns>The rows.</returns>
    public static IReadOnlyList<HistoryItem> Workouts(this HistoryViewModel history)
    {
        return [.. history.Rows.OfType<HistoryItem>()];
    }

    /// <summary>Groups the rows of History by their date heading, as the list shows them.</summary>
    /// <param name="history">The History screen.</param>
    /// <returns>Each date with its workouts and its sessions of other apps, the newest date first.</returns>
    public static IReadOnlyList<HistoryDayRows> Days(this HistoryViewModel history)
    {
        List<HistoryDayRows> days = [];
        for (int index = 0; index < history.Rows.Count; index++)
        {
            if (history.Rows[index] is not HistoryHeading heading)
            {
                continue;
            }

            IEnumerable<object> under = history.Rows.Skip(index + 1).TakeWhile(static row => row is not HistoryHeading);
            days.Add(new HistoryDayRows(heading.Text, [.. under.OfType<HistoryItem>()], [.. under.OfType<ImportedHistoryItem>()]));
        }

        return days;
    }
}

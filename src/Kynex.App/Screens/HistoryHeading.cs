using System;
using Kynex.App.Formatting;

namespace Kynex.App.Screens;

/// <summary>
/// The heading of one local date in the History list. The first heading has no space above it. It formats the date the
/// first time the list reads it, so a long history formats only the headings on the screen.
/// </summary>
/// <param name="date">The local date.</param>
/// <param name="isFirst">A value indicating whether the heading is the first row of the list.</param>
/// <param name="formatter">The value formatter.</param>
internal sealed class HistoryHeading(DateOnly date, bool isFirst, ValueFormatter formatter)
{
    /// <summary>Gets the date, as text.</summary>
    public string Text => field ??= formatter.LongDate(date);

    /// <summary>Gets a value indicating whether the heading is the first row of the list.</summary>
    public bool IsFirst => isFirst;
}

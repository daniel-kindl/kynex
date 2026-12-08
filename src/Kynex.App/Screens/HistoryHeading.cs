namespace Kynex.App.Screens;

/// <summary>The heading of one local date in the History list. The first heading has no space above it.</summary>
/// <param name="Text">The date, as text.</param>
/// <param name="IsFirst">A value indicating whether the heading is the first row of the list.</param>
internal sealed record HistoryHeading(string Text, bool IsFirst);

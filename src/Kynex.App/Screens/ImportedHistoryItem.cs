namespace Kynex.App.Screens;

/// <summary>
/// A session of another app in History (R-032, HC-001). It is text with its origin, not a button: Kynex cannot open,
/// edit or delete it.
/// </summary>
/// <param name="Times">The local start and end time, with "next day" when the session ends on a later date.</param>
/// <param name="Kind">The exercise type.</param>
/// <param name="Duration">The time from the start to the end.</param>
/// <param name="Source">The origin, for example "From Runner".</param>
/// <param name="AccessibleName">The text that a screen reader reads for the row.</param>
internal sealed record ImportedHistoryItem(string Times, string Kind, string Duration, string Source, string AccessibleName);

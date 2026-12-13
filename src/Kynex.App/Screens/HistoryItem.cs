using System;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>A finished workout in the History list.</summary>
/// <param name="SessionId">The session.</param>
/// <param name="Date">The local date of the start.</param>
/// <param name="Names">The names of the activities in their order, or a text that says there are none.</param>
/// <param name="Times">The local start and end time, with "next day" when the workout ends on a later date.</param>
/// <param name="Duration">The active time.</param>
/// <param name="Size">The number of exercises and sets, as text.</param>
/// <param name="Detail">The times and the number of sets, as one secondary line of the row.</param>
/// <param name="AccessibleName">The text that a screen reader reads for the row.</param>
/// <param name="OpenCommand">Opens the detail.</param>
internal sealed record HistoryItem(Guid SessionId, string Date, string Names, string Times, string Duration, string Size, string Detail, string AccessibleName, AsyncCommand OpenCommand);

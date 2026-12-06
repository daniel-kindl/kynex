using System;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>A finished workout in the History list.</summary>
/// <param name="SessionId">The session.</param>
/// <param name="Date">The local date of the start.</param>
/// <param name="Times">The local start and end time, with "next day" when the workout ends on a later date.</param>
/// <param name="Duration">The active time.</param>
/// <param name="Size">The number of exercises and sets, as text.</param>
/// <param name="AccessibleName">The text that a screen reader reads for the row.</param>
/// <param name="OpenCommand">Opens the detail.</param>
internal sealed record HistoryItem(Guid SessionId, string Date, string Times, string Duration, string Size, string AccessibleName, AsyncCommand OpenCommand);

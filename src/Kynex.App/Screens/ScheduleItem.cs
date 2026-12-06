using System;
using Kynex.App.Presentation;

namespace Kynex.App.Screens;

/// <summary>A planned routine on a weekday of the weekly schedule.</summary>
/// <param name="AssignmentId">The assignment.</param>
/// <param name="Name">The name of the routine.</param>
/// <param name="ReminderText">The time of the reminder, or the text that says that the plan has no reminder.</param>
/// <param name="StateText">The state of the next date: next, skipped or done, with the date.</param>
/// <param name="IsSkipped">True when the user skipped the next date.</param>
/// <param name="SkipLabel">The label of the skip button: skip the next date, or take the skip back.</param>
/// <param name="MoveName">The text that a screen reader reads for the move button.</param>
/// <param name="TimeName">The text that a screen reader reads for the time button.</param>
/// <param name="SkipName">The text that a screen reader reads for the skip button.</param>
/// <param name="RemoveName">The text that a screen reader reads for the remove button.</param>
/// <param name="MoveCommand">Asks for the new weekday.</param>
/// <param name="TimeCommand">Asks for the reminder time.</param>
/// <param name="SkipCommand">Skips the next date, or takes the skip back.</param>
/// <param name="RemoveCommand">Asks before it removes the plan.</param>
internal sealed record ScheduleItem(
    Guid AssignmentId,
    string Name,
    string ReminderText,
    string StateText,
    bool IsSkipped,
    string SkipLabel,
    string MoveName,
    string TimeName,
    string SkipName,
    string RemoveName,
    AsyncCommand MoveCommand,
    AsyncCommand TimeCommand,
    AsyncCommand SkipCommand,
    AsyncCommand RemoveCommand);

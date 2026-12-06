namespace Kynex.Core.Schedule;

/// <summary>A reminder that is due now, and what to do with it.</summary>
/// <param name="Occurrence">The occurrence.</param>
/// <param name="Suppression">Why the reminder stays silent, or <see cref="ReminderSuppression.None"/> to show it.</param>
public sealed record DueReminder(ReminderOccurrence Occurrence, ReminderSuppression Suppression);

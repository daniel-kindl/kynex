using System.Collections.Generic;

namespace Kynex.Core.Schedule;

/// <summary>What the reminders do now: the reminders that are due, and the next one to schedule.</summary>
/// <param name="Due">The reminders that are due now, the earliest first. Each one needs a decision.</param>
/// <param name="Next">The next reminder after now that can still show, or null when there is none.</param>
public sealed record ReminderPlan(IReadOnlyList<DueReminder> Due, ReminderOccurrence? Next);

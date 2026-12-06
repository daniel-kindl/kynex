using System.Collections.Generic;

namespace Kynex.Core.Schedule;

/// <summary>What the reminders do now: the reminders that are due, the ones that came too late, and the next one to schedule.</summary>
/// <param name="Due">The reminders that are due now, the earliest first. Each one needs a decision.</param>
/// <param name="Expired">
/// The reminders whose time passed more than <see cref="ReminderPlanner.LateTolerance"/> ago and that have no decision.
/// Each one needs a decision, so that the loss is stored and logged. It is never shown.
/// </param>
/// <param name="Next">
/// The next reminder that can still show, or null when there is none. It can be a reminder whose time just passed and
/// whose alarm has not come yet, so that a new alarm for it fires at once.
/// </param>
public sealed record ReminderPlan(IReadOnlyList<DueReminder> Due, IReadOnlyList<DueReminder> Expired, ReminderOccurrence? Next);

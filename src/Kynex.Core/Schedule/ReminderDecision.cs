using System;

namespace Kynex.Core.Schedule;

/// <summary>
/// The stored decision for one due occurrence. A decided occurrence never gets a second alert, also not after a restart
/// or a change of the clock.
/// </summary>
/// <param name="Key">The occurrence.</param>
/// <param name="Kind">What Kynex decided.</param>
/// <param name="Decided">The instant of the decision.</param>
public sealed record ReminderDecision(OccurrenceKey Key, ReminderDecisionKind Kind, DateTimeOffset Decided);

using System;
using Kynex.Core.Training;

namespace Kynex.Core.Schedule;

/// <summary>
/// Receives the outcomes of the reminder checks for the log. No call carries a routine name, an exercise name or a
/// workout value.
/// </summary>
public interface IReminderListener
{
    /// <summary>Reports the decision for a due reminder.</summary>
    /// <param name="kind">The decision.</param>
    void OnDecided(ReminderDecisionKind kind);

    /// <summary>Reports what the platform did with a reminder that Kynex decided to show.</summary>
    /// <param name="outcome">The outcome.</param>
    void OnShown(ReminderShowOutcome outcome);

    /// <summary>Reports what the platform did with the request for the next alarm.</summary>
    /// <param name="trigger">Why the check ran.</param>
    /// <param name="outcome">The outcome.</param>
    void OnScheduled(ReminderTrigger trigger, ReminderScheduleOutcome outcome);

    /// <summary>
    /// Reports that the store failed during a check. The check shows no reminder and sets no alarm, so that no alert
    /// comes twice. A later check goes on.
    /// </summary>
    /// <param name="trigger">Why the check ran.</param>
    /// <param name="exception">The store failure.</param>
    void OnStoreFailed(ReminderTrigger trigger, WorkoutStoreException exception);

    /// <summary>Reports an unexpected failure of the platform adapter. The check ends and a later check goes on.</summary>
    /// <param name="exception">The failure. Its message is not for the log.</param>
    void OnFault(Exception exception);
}

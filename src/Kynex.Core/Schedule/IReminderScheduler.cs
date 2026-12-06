namespace Kynex.Core.Schedule;

/// <summary>
/// Asks the platform for one alarm at the next reminder. Kynex keeps one alarm at most: a new request replaces the one
/// before. The platform alarm only wakes Kynex. The reminder check decides what to show.
/// </summary>
public interface IReminderScheduler
{
    /// <summary>Sets the alarm for the next reminder and replaces the alarm before.</summary>
    /// <param name="occurrence">The next reminder.</param>
    /// <returns>What the platform did. The method does not throw when the platform refuses.</returns>
    ReminderScheduleOutcome Schedule(ReminderOccurrence occurrence);

    /// <summary>Cancels the alarm. No reminder is next.</summary>
    void Cancel();
}

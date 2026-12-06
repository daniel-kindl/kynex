namespace Kynex.Core.Schedule;

/// <summary>Shows a reminder as a notification of the platform.</summary>
public interface IReminderNotifier
{
    /// <summary>
    /// Gets a value indicating whether the user blocked the notifications of Kynex. A blocked reminder is decided and
    /// not shown, so that it does not come later when the user allows the notifications.
    /// </summary>
    bool IsBlocked { get; }

    /// <summary>Shows the reminder of an occurrence. A second call for the same occurrence is not made.</summary>
    /// <param name="occurrence">The occurrence.</param>
    /// <returns>What the platform did. The method does not throw when the platform refuses.</returns>
    ReminderShowOutcome Show(ReminderOccurrence occurrence);
}

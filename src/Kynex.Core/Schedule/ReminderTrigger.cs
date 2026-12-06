namespace Kynex.Core.Schedule;

/// <summary>Why the reminders are checked. The trigger decides whether a reminder whose time just passed can still show.</summary>
public enum ReminderTrigger
{
    /// <summary>The alarm of the next reminder fired.</summary>
    Alarm = 0,

    /// <summary>The phone started again, or the app was updated. The alarms of the platform are gone.</summary>
    Restart = 1,

    /// <summary>The wall clock or the time zone of the phone changed.</summary>
    ClockChanged = 2,

    /// <summary>The user changed the schedule or the switch of the reminders.</summary>
    Edited = 3,

    /// <summary>The app started or came to the front, or the user changed a permission.</summary>
    Launch = 4,
}

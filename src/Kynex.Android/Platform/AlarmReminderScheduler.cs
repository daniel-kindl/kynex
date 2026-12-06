using Android.App;
using Android.Content;
using Kynex.Core.Schedule;

namespace Kynex.Android.Platform;

/// <summary>
/// Keeps one alarm of the platform for the next reminder. An exact alarm needs the "Alarms and reminders" special
/// access, which Android 14 and newer deny until the user allows it. Without it, the scheduler asks for an inexact alarm
/// that can come late, and the log says so. A platform that refuses both gives <see cref="ReminderScheduleOutcome.Rejected"/>.
/// The alarm only wakes <see cref="ReminderReceiver"/>. The reminder check decides what to show.
/// </summary>
/// <param name="context">The application context.</param>
internal sealed class AlarmReminderScheduler(Context context) : IReminderScheduler
{
    /// <inheritdoc/>
    public ReminderScheduleOutcome Schedule(ReminderOccurrence occurrence)
    {
        System.ArgumentNullException.ThrowIfNull(occurrence);
        AlarmManager manager = Manager();
        long at = occurrence.Due.ToUnixTimeMilliseconds();
        using PendingIntent pending = ReminderReceiver.AlarmIntent(context, PendingIntentFlags.UpdateCurrent);
        if (manager.CanScheduleExactAlarms())
        {
            try
            {
                manager.SetExactAndAllowWhileIdle(AlarmType.RtcWakeup, at, pending);
                return ReminderScheduleOutcome.Exact;
            }
            catch (Java.Lang.SecurityException)
            {
                // The user took the access back after the check. Fall through to the inexact alarm.
            }
        }

        try
        {
            manager.SetAndAllowWhileIdle(AlarmType.RtcWakeup, at, pending);
            return ReminderScheduleOutcome.Inexact;
        }
        catch (Java.Lang.SecurityException)
        {
            return ReminderScheduleOutcome.Rejected;
        }
    }

    /// <inheritdoc/>
    public void Cancel()
    {
        using PendingIntent pending = ReminderReceiver.AlarmIntent(context, PendingIntentFlags.UpdateCurrent);
        Manager().Cancel(pending);
    }

    private AlarmManager Manager()
    {
        return (AlarmManager)context.GetSystemService(Context.AlarmService)!;
    }
}

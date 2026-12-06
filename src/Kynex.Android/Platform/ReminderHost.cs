using System;
using Android.Content;
using Kynex.Core.Schedule;
using Kynex.Infrastructure.Schedule;

namespace Kynex.Android.Platform;

/// <summary>
/// Creates the weekly schedule and the reminder check of the process. The reminder check has its own lazy entry, so
/// the alarm receiver of a restarted phone does not start the Bluetooth capture. The reminders use the wall clock of
/// the device, because a reminder follows the clock that the user sees.
/// </summary>
internal static class ReminderHost
{
    private static readonly Lazy<ScheduleCommands> s_schedule = new(static () => new ScheduleCommands(AppHost.Store, TimeProvider.System));
    private static readonly Lazy<ReminderCoordinator> s_reminders = new(Create);

    /// <summary>Gets the weekly schedule commands of the process.</summary>
    public static ScheduleCommands Schedule => s_schedule.Value;

    /// <summary>Gets the reminder check. The UI and the reminder receiver share it, so the checks run one at a time.</summary>
    public static ReminderCoordinator Reminders => s_reminders.Value;

    /// <summary>Gets the log of the reminder check.</summary>
    public static ReminderLog Log { get; } = new(new AndroidLogger<ReminderLog>());

    private static ReminderCoordinator Create()
    {
        Context context = global::Android.App.Application.Context;
        return new ReminderCoordinator(
            AppHost.Store,
            Schedule,
            TimeProvider.System,
            new AlarmReminderScheduler(context),
            new ReminderNotifier(context),
            Log);
    }
}

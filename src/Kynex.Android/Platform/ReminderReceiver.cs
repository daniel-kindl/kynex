using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Kynex.Core.Schedule;
using Kynex.Infrastructure.Storage;

namespace Kynex.Android.Platform;

/// <summary>
/// Wakes the reminder check. It receives the alarm of the next reminder, and the broadcasts after which the alarms of the
/// platform are gone or wrong: the phone started again, Kynex was updated, the clock or the time zone changed, and the
/// user allowed exact alarms. Each one runs the same check, which reads the stored schedule. So the alarm that the check
/// sets is the only state that the platform holds. Android sends the exact alarm broadcast only when the user allows the
/// access. When the user takes the access back, Android cancels the alarms and sends nothing, so the app checks the
/// reminders each time it comes to the front, and the check then sets an inexact alarm. The receiver keeps the broadcast
/// open until the check ends, up to a limit that is shorter than the limit of Android.
/// </summary>
[BroadcastReceiver(Name = "dev.danielkindl.kynex.ReminderReceiver", Enabled = true, Exported = false)]
[IntentFilter(
    [
        Intent.ActionBootCompleted,
        Intent.ActionMyPackageReplaced,
        Intent.ActionTimeChanged,
        Intent.ActionTimezoneChanged,
        AlarmManager.ActionScheduleExactAlarmPermissionStateChanged,
    ])]
public sealed class ReminderReceiver : BroadcastReceiver
{
    /// <summary>The action of the alarm. Only the alarm intent of <see cref="AlarmIntent"/> carries it.</summary>
    internal const string ACTION_ALARM = "dev.danielkindl.kynex.action.REMINDER";

    private const int ALARM_REQUEST = 20;

    private static readonly TimeSpan s_limit = TimeSpan.FromSeconds(8);

    /// <summary>Creates the pending intent of the alarm. It is explicit and immutable, so no other app can send it.</summary>
    /// <param name="context">The context.</param>
    /// <param name="flags">The extra flags, for example the flag that updates an alarm that is set.</param>
    /// <returns>The pending intent. Two calls give equal intents, so the platform keeps one alarm.</returns>
    internal static PendingIntent AlarmIntent(Context context, PendingIntentFlags flags)
    {
        using Intent intent = new(context, typeof(ReminderReceiver));
        _ = intent.SetAction(ACTION_ALARM);
        return PendingIntent.GetBroadcast(context, ALARM_REQUEST, intent, PendingIntentFlags.Immutable | flags)!;
    }

    /// <summary>Runs the reminder check for the broadcast.</summary>
    /// <param name="context">The context.</param>
    /// <param name="intent">The broadcast.</param>
    public override void OnReceive(Context? context, Intent? intent)
    {
        if (TriggerFor(intent?.Action) is not { } trigger)
        {
            return;
        }

        PendingResult? pending = GoAsync();
        _ = RunAsync(trigger, pending);
    }

    private static ReminderTrigger? TriggerFor(string? action)
    {
        return action switch
        {
            ACTION_ALARM => ReminderTrigger.Alarm,
            Intent.ActionBootCompleted or Intent.ActionMyPackageReplaced => ReminderTrigger.Restart,
            Intent.ActionTimeChanged or Intent.ActionTimezoneChanged => ReminderTrigger.ClockChanged,
            AlarmManager.ActionScheduleExactAlarmPermissionStateChanged => ReminderTrigger.Launch,
            _ => null,
        };
    }

    [SuppressMessage(
        "Design",
        "CA1031:Do not catch general exception types",
        Justification = "The broadcast ends in a task that no one awaits. A failure goes to the log, and the broadcast always finishes.")]
    private static async Task RunAsync(ReminderTrigger trigger, PendingResult? pending)
    {
        try
        {
            if (trigger == ReminderTrigger.ClockChanged)
            {
                // The runtime caches the local time zone. The check must read the new one.
                TimeZoneInfo.ClearCachedData();
            }

            using CancellationTokenSource limit = new(s_limit);
            await AppHost.Reminders.CheckAsync(trigger, limit.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            // The check goes on in the process. The broadcast ends so that Android does not stop the process.
        }
        catch (StoreMigrationException)
        {
            // The store logged the failure.
        }
        catch (Exception exception)
        {
            AppHost.ReminderLog.OnFault(exception);
        }
        finally
        {
            pending?.Finish();
        }
    }
}

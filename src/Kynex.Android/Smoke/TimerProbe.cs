using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Service.Notification;
using Kynex.Android.Platform;
using Kynex.App;
using Kynex.Core.Training;

namespace Kynex.Android.Smoke;

/// <summary>
/// The checks of the timer alerts that run without a person (R6, R16, R24). The notification check posts the notification of a
/// timed set and of its overtime through the code of the app, and reads them back from the system. The cue check runs each cue
/// on the platform. A phone without a vibrator passes the cue check with that said, because the check cannot feel a vibration.
/// </summary>
/// <param name="service">The smoke service, which owns the notification channel.</param>
internal sealed class TimerProbe(Service service)
{
    private const int NOTIFICATION_ID = 1002;
    private const int REQUEST_CODE = 20;
    private const string ACTION_STOP_SET = "dev.danielkindl.kynex.action.STOP_SET";

    /// <summary>Runs both checks.</summary>
    /// <returns>A task that completes when both checks reported.</returns>
    public async Task RunAsync()
    {
        await CheckNotificationAsync().ConfigureAwait(false);
        CheckCues();
    }

    private static string Format(bool value)
    {
        return value ? "true" : "false";
    }

    private async Task CheckNotificationAsync()
    {
        NotificationManager manager = (NotificationManager)service.GetSystemService(Context.NotificationService)!;
        Notification? set = await PostAsync(manager, new TimerStatus(TimerKind.Run, "Smoke set", 1, TimeSpan.FromSeconds(15)), withStop: true).ConfigureAwait(false);
        string? failure = Verify(set, countDown: true, stopLabel: "Stop set");
        Notification? overtime = await PostAsync(manager, new TimerStatus(TimerKind.Overtime, "Smoke set", 1, TimeSpan.FromSeconds(4)), withStop: true).ConfigureAwait(false);
        failure ??= Verify(overtime, countDown: false, stopLabel: "Stop set");
        Notification? rest = await PostAsync(manager, new TimerStatus(TimerKind.Rest, string.Empty, 0, TimeSpan.FromSeconds(60)), withStop: false).ConfigureAwait(false);
        failure ??= Verify(rest, countDown: true, stopLabel: null);
        manager.Cancel(NOTIFICATION_ID);
        if (failure is null)
        {
            SmokeReport.Pass(SmokeChecks.TIMER_NOTIFICATION, "set countdown+stop, overtime count-up+stop, rest countdown, no per-second update");
        }
        else
        {
            SmokeReport.Fail(SmokeChecks.TIMER_NOTIFICATION, failure);
        }
    }

    private async Task<Notification?> PostAsync(NotificationManager manager, TimerStatus status, bool withStop)
    {
        using Intent stopIntent = new(service, service.GetType());
        _ = stopIntent.SetAction(ACTION_STOP_SET);
        using PendingIntent stop = PendingIntent.GetService(service, REQUEST_CODE, stopIntent, PendingIntentFlags.Immutable | PendingIntentFlags.UpdateCurrent)!;
        using Notification.Builder builder = new(service, SmokeRun.CHANNEL_ID);
        _ = builder.SetSmallIcon(Resource.Drawable.ic_stat_kynex).SetOnlyAlertOnce(onlyAlertOnce: true);
        RecordingNotificationBuilder.AddTimer(service, builder, status, withStop ? stop : null);
        using Notification notification = builder.Build();
        manager.Notify(NOTIFICATION_ID, notification);
        for (int attempt = 0; attempt < 50; attempt++)
        {
            StatusBarNotification? posted = manager.GetActiveNotifications()?.FirstOrDefault(active => active.Id == NOTIFICATION_ID && active.Notification?.When == notification.When);
            if (posted?.Notification is { } shown)
            {
                return shown;
            }

            await Task.Delay(100).ConfigureAwait(false);
        }

        return null;
    }

    private static string? Verify(Notification? shown, bool countDown, string? stopLabel)
    {
        if (shown?.Extras is not { } extras)
        {
            return "timer notification not in active notifications after 5 s";
        }

        bool chronometer = extras.GetBoolean(Notification.ExtraShowChronometer);
        bool counting = extras.GetBoolean(Notification.ExtraChronometerCountDown);
        string[] actions = [.. (shown.Actions ?? []).Select(static action => action.Title?.ToString() ?? string.Empty)];
        bool stopOk = stopLabel is null ? actions.Length == 0 : actions.SequenceEqual([stopLabel], StringComparer.Ordinal);
        return chronometer && counting == countDown && stopOk
            ? null
            : string.Create(CultureInfo.InvariantCulture, $"chronometer={Format(chronometer)} countdown={Format(counting)} (want {Format(countDown)}) actions={actions.Length}");
    }

    private void CheckCues()
    {
        TimerAlertPreference preference = new() { Mode = TimerAlertMode.Vibration };
        AndroidTimerCues cues = new(service, preference);
        cues.LeadInTick(3);
        cues.CountdownTick(1);
        cues.Finished();
        cues.RestFinished();
        preference.Mode = TimerAlertMode.SoundAndVibration;
        cues.Finished();
        preference.Mode = TimerAlertMode.Off;
        cues.Finished();
        string vibrator = cues.HasVibrator ? "vibrator=present" : "vibrator=absent (vibration not felt by the check, skipped)";
        if (cues.Failures == 0)
        {
            SmokeReport.Pass(SmokeChecks.TIMER_CUES, vibrator);
        }
        else
        {
            SmokeReport.Fail(SmokeChecks.TIMER_CUES, string.Create(CultureInfo.InvariantCulture, $"failures={cues.Failures} {vibrator}"));
        }
    }
}

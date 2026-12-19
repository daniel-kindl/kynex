using Android.App;
using Android.Content;
using Kynex.Core.Recording;
using Kynex.Core.Training;

namespace Kynex.Android.Platform;

/// <summary>
/// The workout notification of the recording service. Show starts the foreground service for the open session, or
/// changes its notification. The service has the type specialUse for the timers, and connectedDevice too with a Bluetooth permission. Hide stops the service.
/// The first show asks for the notification permission once.
/// </summary>
/// <param name="context">The application context.</param>
/// <param name="permission">Asks for the notification permission through the activity that shows.</param>
internal sealed class RecordingNotification(Context context, ActivityNotificationAccess permission) : IWorkoutNotificationController
{
    /// <inheritdoc/>
    public bool IsBlocked => !((NotificationManager)context.GetSystemService(Context.NotificationService)!).AreNotificationsEnabled();

    /// <inheritdoc/>
    public void Show(WorkoutSession session)
    {
        RecordingService.SetSession(session);
        if (RecordingService.Running is { } running)
        {
            running.Refresh();
            return;
        }

        if (IsBlocked)
        {
            permission.RequestOnce();
        }

        using Intent intent = new(context, typeof(RecordingService));
        _ = intent.SetAction(RecordingService.ACTION_SHOW);
        _ = context.StartForegroundService(intent);
    }

    /// <inheritdoc/>
    public void Hide()
    {
        RecordingService.ClearSession();
        RecordingService.Running?.StopForSessionEnd();
    }
}

using Android;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Kynex.Core.Recording;
using Kynex.Core.Training;

namespace Kynex.Android.Platform;

/// <summary>
/// The workout notification of the recording service. Show starts the foreground service for the open session, or
/// changes its notification. Without a Bluetooth permission, Show starts no service. Hide stops the service.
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

        if (!CanStartConnectedDevice())
        {
            // Android refuses a connectedDevice service without a Bluetooth permission, and a refused start ends the
            // app. The workout goes on in the app. A grant syncs the recording again, and that show starts the service.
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

    /// <summary>
    /// Gets whether Android allows a connectedDevice service. Of the permissions that Android accepts for the type, the
    /// manifest declares Bluetooth connect and Bluetooth scan.
    /// </summary>
    /// <returns>True when one of them is granted.</returns>
    private bool CanStartConnectedDevice()
    {
        return context.CheckSelfPermission(Manifest.Permission.BluetoothConnect) == Permission.Granted
            || context.CheckSelfPermission(Manifest.Permission.BluetoothScan) == Permission.Granted;
    }

    /// <inheritdoc/>
    public void Hide()
    {
        RecordingService.ClearSession();
        RecordingService.Running?.StopForSessionEnd();
    }
}

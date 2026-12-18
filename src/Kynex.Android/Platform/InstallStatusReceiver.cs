using System;
using System.Threading;
using System.Threading.Tasks;
using Android.Content;
using Android.Content.PM;

namespace Kynex.Android.Platform;

/// <summary>
/// Gets the result of the installer session (R22). When Android needs the user action, the receiver checks again that no
/// workout is open, and then opens the confirmation of the Android installer. A cancel or a failure goes to the updater,
/// so Settings shows it. A success replaces the app. Another app cannot send it, because it is not exported.
/// </summary>
[BroadcastReceiver(Name = "dev.danielkindl.kynex.InstallStatusReceiver", Exported = false)]
public sealed class InstallStatusReceiver : BroadcastReceiver
{
    /// <summary>Takes the status of the installer session.</summary>
    /// <param name="context">The context.</param>
    /// <param name="intent">The status intent of the installer.</param>
    public override void OnReceive(Context? context, Intent? intent)
    {
        PackageInstallStatus status = (PackageInstallStatus)(intent?.GetIntExtra(PackageInstaller.ExtraStatus, (int)PackageInstallStatus.Failure) ?? (int)PackageInstallStatus.Failure);
        int session = intent?.GetIntExtra(PackageInstaller.ExtraSessionId, -1) ?? -1;
        if (status == PackageInstallStatus.PendingUserAction)
        {
            Confirm(context, intent, session);
        }
        else if (status != PackageInstallStatus.Success)
        {
            // A success replaces the app. Each other status leaves the app and the data as they were. The updater
            // ignores the result of a session that already ended, such as one that the workout guard abandoned.
            UpdateHost.Updater?.OnInstallerFinished(session, cancelled: status == PackageInstallStatus.FailureAborted);
        }
    }

    private void Confirm(Context? context, Intent? intent, int session)
    {
        if (context is null || intent?.GetParcelableExtra(Intent.ExtraIntent, Java.Lang.Class.FromType(typeof(Intent))) is not Intent confirm)
        {
            UpdateHost.Updater?.OnInstallerFinished(session, cancelled: false);
            return;
        }

        PendingResult? pending = GoAsync();
        _ = Task.Run(async () =>
        {
            try
            {
                await ConfirmUnlessWorkoutAsync(context, confirm, session).ConfigureAwait(false);
            }
            finally
            {
                pending?.Finish();
            }
        });
    }

    /// <summary>
    /// Opens the confirmation of Android only when no workout is open. The session copied the APK after the last check of
    /// the guard, and the user can start a workout in that time. Then the session is abandoned.
    /// </summary>
    /// <param name="context">The context.</param>
    /// <param name="confirm">The confirmation intent of Android.</param>
    /// <param name="session">The installer session, or -1 when the intent has none.</param>
    /// <returns>A task that completes after the confirmation opens or the session is abandoned.</returns>
    private static async Task ConfirmUnlessWorkoutAsync(Context context, Intent confirm, int session)
    {
        bool allowed = false;
        try
        {
            allowed = UpdateHost.Updater is { } updater && await updater.MayConfirmInstallAsync(session, CancellationToken.None).ConfigureAwait(false);
        }
        catch (Exception exception) when (exception is not OutOfMemoryException)
        {
            UpdateHost.OnHostFailed("install confirm", exception);
        }

        if (!allowed)
        {
            Abandon(context, session);
            return;
        }

        _ = confirm.AddFlags(ActivityFlags.NewTask);
        try
        {
            context.StartActivity(confirm);
        }
        catch (ActivityNotFoundException exception)
        {
            UpdateHost.OnHostFailed("install confirm", exception);
            Abandon(context, session);
            UpdateHost.Updater?.OnInstallerFinished(session, cancelled: false);
        }
    }

    private static void Abandon(Context context, int session)
    {
        if (session < 0)
        {
            return;
        }

        try
        {
            context.PackageManager?.PackageInstaller.AbandonSession(session);
        }
        catch (Java.Lang.SecurityException exception)
        {
            UpdateHost.OnHostFailed("install abandon", exception);
        }
    }
}

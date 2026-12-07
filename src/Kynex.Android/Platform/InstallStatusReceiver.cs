using Android.Content;
using Android.Content.PM;
using Kynex.Core.Updates;

namespace Kynex.Android.Platform;

/// <summary>
/// Gets the result of the installer session. When Android needs the user action, the receiver opens the confirmation of
/// the Android installer. A cancel or a failure goes to the updater, so the screen shows it and the APK stays. A success
/// replaces the app. Another app cannot send it, because it is not exported.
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
        if (status == PackageInstallStatus.PendingUserAction)
        {
            Confirm(context, intent);
        }
        else if (status != PackageInstallStatus.Success)
        {
            // A success replaces the app. Each other status leaves the app and the data as they were.
            UpdateHost.Center?.OnInstallerFinished(status == PackageInstallStatus.FailureAborted ? InstallerOutcome.Cancelled : InstallerOutcome.Failed);
        }
    }

    private static void Confirm(Context? context, Intent? intent)
    {
        if (context is null || intent?.GetParcelableExtra(Intent.ExtraIntent, Java.Lang.Class.FromType(typeof(Intent))) is not Intent confirm)
        {
            UpdateHost.Center?.OnInstallerFinished(InstallerOutcome.Failed);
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
            UpdateHost.Center?.OnInstallerFinished(InstallerOutcome.Failed);
        }
    }
}

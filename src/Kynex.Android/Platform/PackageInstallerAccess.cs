using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Provider;
using Kynex.Core.Updates;

namespace Kynex.Android.Platform;

/// <summary>
/// The Android package installer (R-048, UPD-001 step 7). Kynex writes the verified APK into an installer session that
/// requires the user action, so Android always asks the user to confirm. The result goes to
/// <see cref="InstallStatusReceiver"/>. Kynex never installs silently.
/// </summary>
/// <param name="context">The application context.</param>
/// <param name="apkPath">The path of the verified APK in the app-private download folder.</param>
internal sealed class PackageInstallerAccess(Context context, string apkPath) : IPackageInstallerAccess
{
    private const string APK_NAME = "kynex.apk";

    /// <inheritdoc/>
    public bool CanRequestInstalls => context.PackageManager?.CanRequestPackageInstalls() == true;

    /// <inheritdoc/>
    public void OpenInstallSettings()
    {
        using global::Android.Net.Uri package = global::Android.Net.Uri.Parse("package:" + context.PackageName)!;
        using Intent settings = new(Settings.ActionManageUnknownAppSources, package);
        _ = settings.AddFlags(ActivityFlags.NewTask);
        try
        {
            context.StartActivity(settings);
        }
        catch (ActivityNotFoundException exception)
        {
            UpdateHost.OnHostFailed("install settings", exception);
        }
    }

    /// <inheritdoc/>
    public Task<bool> InstallPendingAsync(CancellationToken cancellationToken)
    {
        return Task.Run(Install, cancellationToken);
    }

    private bool Install()
    {
        PackageInstaller? installer = context.PackageManager?.PackageInstaller;
        if (installer is null)
        {
            return false;
        }

        try
        {
            long length = new FileInfo(apkPath).Length;
            using PackageInstaller.SessionParams parameters = new(PackageInstallMode.FullInstall);
            parameters.SetAppPackageName(context.PackageName);
            parameters.SetSize(length);
            parameters.SetRequireUserAction((int)PackageInstallUserAction.Required);
            int sessionId = installer.CreateSession(parameters);
            using PackageInstaller.Session session = installer.OpenSession(sessionId);
            try
            {
                Write(session, length);
                using Intent result = new(context, typeof(InstallStatusReceiver));
                using PendingIntent status = PendingIntent.GetBroadcast(context, sessionId, result, PendingIntentFlags.Mutable | PendingIntentFlags.UpdateCurrent)!;
                session.Commit(status.IntentSender);
                return true;
            }
            catch
            {
                session.Abandon();
                throw;
            }
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException or Java.Lang.Exception)
        {
            UpdateHost.OnHostFailed("install", exception);
            return false;
        }
    }

    private void Write(PackageInstaller.Session session, long length)
    {
        using FileStream input = new(apkPath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using Stream output = session.OpenWrite(APK_NAME, 0, length);
        input.CopyTo(output);
        output.Flush();
        session.Fsync(output);
    }
}

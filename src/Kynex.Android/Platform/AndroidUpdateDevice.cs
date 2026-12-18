using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Android.App;
using Android.Content;
using Android.Content.PM;
using Android.Provider;
using Kynex.Core.Updates;

namespace Kynex.Android.Platform;

/// <summary>
/// The Android side of the updater (R22): the installed app and its signer, the APK in the cache folder, the install
/// permission and the package installer. Kynex writes the verified APK into an installer session that requires the user
/// action, so Android always asks the user to confirm. The result goes to <see cref="InstallStatusReceiver"/>.
/// </summary>
/// <param name="context">The application context.</param>
internal sealed class AndroidUpdateDevice(Context context) : IUpdateDevice
{
    private const string APK_NAME = "kynex.apk";

    /// <inheritdoc/>
    public string ApkPath { get; } = Path.Combine(
        Directory.CreateDirectory(Path.Combine(context.CacheDir?.AbsolutePath ?? throw new InvalidOperationException("The app has no cache folder."), "updates")).FullName,
        "kynex-update.apk");

    /// <inheritdoc/>
    public bool CanRequestInstalls => context.PackageManager?.CanRequestPackageInstalls() == true;

    /// <inheritdoc/>
    public InstalledApp? ReadInstalled()
    {
        try
        {
            PackageInfo? info = context.PackageManager?.GetPackageInfo(context.PackageName ?? string.Empty, PackageManager.PackageInfoFlags.Of((long)PackageInfoFlagsLong.GetSigningCertificates));
            return info is { PackageName: { } name } && Signers(info) is [string signer] ? new InstalledApp(name, info.LongVersionCode, signer) : null;
        }
        catch (Java.Lang.Exception exception)
        {
            UpdateHost.OnHostFailed("read app", exception);
            return null;
        }
    }

    /// <inheritdoc/>
    public Task<ApkFacts?> InspectAsync(string path, CancellationToken cancellationToken)
    {
        return Task.Run(() => Inspect(path), cancellationToken);
    }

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
    public Task<bool> InstallAsync(string path, Action<int> committing, CancellationToken cancellationToken)
    {
        return Task.Run(() => Install(path, committing), cancellationToken);
    }

    private static List<string> Signers(PackageInfo info)
    {
        List<string> signers = [];
        foreach (Signature signature in info.SigningInfo?.GetApkContentsSigners() ?? [])
        {
            signers.Add(Convert.ToHexStringLower(SHA256.HashData(signature.ToByteArray() ?? [])));
        }

        return signers;
    }

    private ApkFacts? Inspect(string path)
    {
        try
        {
            PackageInfo? info = context.PackageManager?.GetPackageArchiveInfo(path, PackageManager.PackageInfoFlags.Of((long)PackageInfoFlagsLong.GetSigningCertificates));
            return info is { PackageName: { } name } ? new ApkFacts(name, info.LongVersionCode, Signers(info)) : null;
        }
        catch (Java.Lang.Exception exception)
        {
            UpdateHost.OnHostFailed("inspect", exception);
            return null;
        }
    }

    private bool Install(string path, Action<int> committing)
    {
        PackageInstaller? installer = context.PackageManager?.PackageInstaller;
        if (installer is null)
        {
            return false;
        }

        try
        {
            long length = new FileInfo(path).Length;
            using PackageInstaller.SessionParams parameters = new(PackageInstallMode.FullInstall);
            parameters.SetAppPackageName(context.PackageName);
            parameters.SetSize(length);
            parameters.SetRequireUserAction((int)PackageInstallUserAction.Required);
            int sessionId = installer.CreateSession(parameters);
            using PackageInstaller.Session session = installer.OpenSession(sessionId);
            try
            {
                Write(session, path, length);
                using Intent result = new(context, typeof(InstallStatusReceiver));
                using PendingIntent status = PendingIntent.GetBroadcast(context, sessionId, result, PendingIntentFlags.Mutable | PendingIntentFlags.UpdateCurrent)!;
                committing(sessionId);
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

    private static void Write(PackageInstaller.Session session, string path, long length)
    {
        using FileStream input = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
        using Stream output = session.OpenWrite(APK_NAME, 0, length);
        input.CopyTo(output);
        output.Flush();
        session.Fsync(output);
    }
}

using System;
using System.IO;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Android.Content;
using Android.Content.PM;
using Android.OS;
using Kynex.Core.Updates;

namespace Kynex.Android.Platform;

/// <summary>
/// Reads the installed app and the device for the update check: the version, the version code, the SDK level, the ABIs
/// and the SHA-256 of the installed APK. Kynex hashes the APK once per process on a background thread, so that the
/// check can find an installed APK that a ledger revokes by hash.
/// </summary>
internal static class InstalledApp
{
    private static readonly Lazy<Task<string?>> s_apkSha256 = new(() => Task.Run(HashInstalledApk));

    /// <summary>Reads the installed app and the device.</summary>
    /// <param name="cancellationToken">Cancels the wait for the APK hash.</param>
    /// <returns>The installed release.</returns>
    /// <exception cref="InvalidOperationException">The package information is not available, or its version is not a release version.</exception>
    public static async Task<InstalledRelease> ReadAsync(CancellationToken cancellationToken)
    {
        Context context = global::Android.App.Application.Context;
        PackageInfo info = context.PackageManager?.GetPackageInfo(context.PackageName!, PackageManager.PackageInfoFlags.Of(default(PackageInfoFlagsLong)))
            ?? throw new InvalidOperationException("The package information is not available.");
        ReleaseVersion version = ReleaseVersion.Parse(info.VersionName)
            ?? throw new InvalidOperationException("The app version is not a release version.");
        string? apkSha256 = await s_apkSha256.Value.WaitAsync(cancellationToken).ConfigureAwait(false);
        return new InstalledRelease(version, (int)Math.Min(info.LongVersionCode, int.MaxValue), (int)Build.VERSION.SdkInt, [.. Build.SupportedAbis ?? []])
        {
            ApkSha256 = apkSha256,
        };
    }

    private static string? HashInstalledApk()
    {
        string? path = global::Android.App.Application.Context.ApplicationInfo?.SourceDir;
        if (path is null)
        {
            return null;
        }

        try
        {
            using FileStream apk = new(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            return Convert.ToHexStringLower(SHA256.HashData(apk));
        }
        catch (Exception exception) when (exception is IOException or UnauthorizedAccessException)
        {
            // Without the hash, the check still finds a revoked version by its version number.
            return null;
        }
    }
}

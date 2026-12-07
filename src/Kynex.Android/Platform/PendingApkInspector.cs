using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;
using Android.Content;
using Android.Content.PM;
using Kynex.Core.Updates;

namespace Kynex.Android.Platform;

/// <summary>
/// Reads the pending APK file with the package manager: the application ID, the version, the min SDK and the SHA-256 of
/// each signing certificate (AC-043). Android reads only the file. It does not install anything.
/// </summary>
/// <param name="context">The application context.</param>
/// <param name="apkPath">The path of the verified APK in the app-private download folder.</param>
internal sealed class PendingApkInspector(Context context, string apkPath) : IApkInspector
{
    /// <inheritdoc/>
    public Task<ApkFacts?> InspectPendingAsync(CancellationToken cancellationToken)
    {
        return Task.Run(Inspect, cancellationToken);
    }

    private ApkFacts? Inspect()
    {
        try
        {
            PackageInfo? info = context.PackageManager?.GetPackageArchiveInfo(apkPath, PackageManager.PackageInfoFlags.Of(PackageInfoFlagsLong.GetSigningCertificates));
            if (info is not { PackageName: { } packageName, ApplicationInfo: { } application })
            {
                return null;
            }

            List<string> signers = [];
            foreach (Signature signature in info.SigningInfo?.GetApkContentsSigners() ?? [])
            {
                signers.Add(Convert.ToHexStringLower(SHA256.HashData(signature.ToByteArray() ?? [])));
            }

            return new ApkFacts(packageName, info.LongVersionCode, info.VersionName ?? string.Empty, application.MinSdkVersion, signers);
        }
        catch (Java.Lang.Exception)
        {
            return null;
        }
    }
}

using System.Collections.Generic;

namespace Kynex.Core.Updates;

/// <summary>The installed app and the device, for the upgrade checks.</summary>
/// <param name="Version">The installed release version.</param>
/// <param name="VersionCode">The installed Android version code.</param>
/// <param name="SdkLevel">The Android SDK level of the device.</param>
/// <param name="Abis">The ABIs that the device supports.</param>
public sealed record InstalledRelease(ReleaseVersion Version, int VersionCode, int SdkLevel, IReadOnlyList<string> Abis)
{
    /// <summary>Gets the SHA-256 of the installed APK as 64 lowercase hex characters, or null when the host does not know it.</summary>
    public string? ApkSha256 { get; init; }
}

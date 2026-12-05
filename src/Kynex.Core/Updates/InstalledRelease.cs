using System.Collections.Generic;

namespace Kynex.Core.Updates;

/// <summary>The installed app and the device, for the upgrade checks.</summary>
/// <param name="Version">The installed release version.</param>
/// <param name="VersionCode">The installed Android version code.</param>
/// <param name="SdkLevel">The Android SDK level of the device.</param>
/// <param name="Abis">The ABIs that the device supports.</param>
public sealed record InstalledRelease(ReleaseVersion Version, int VersionCode, int SdkLevel, IReadOnlyList<string> Abis);

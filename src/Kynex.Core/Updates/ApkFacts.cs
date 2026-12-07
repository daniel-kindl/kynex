using System.Collections.Generic;

namespace Kynex.Core.Updates;

/// <summary>What Android reads from the pending APK file, for the checks before the installation (AC-043).</summary>
/// <param name="PackageName">The application ID.</param>
/// <param name="VersionCode">The Android version code.</param>
/// <param name="VersionName">The version name.</param>
/// <param name="MinSdk">The min SDK level.</param>
/// <param name="SignerSha256">The SHA-256 of each signing certificate, in lowercase hex.</param>
public sealed record ApkFacts(string PackageName, long VersionCode, string VersionName, int MinSdk, IReadOnlyList<string> SignerSha256);

namespace Kynex.Core.Updates;

/// <summary>A release that Kynex offers: a newer stable version with exactly one APK.</summary>
/// <param name="Version">The version.</param>
/// <param name="VersionCode">The Android version code of the version.</param>
/// <param name="Apk">The APK of the release.</param>
public sealed record UpdateOffer(ReleaseVersion Version, long VersionCode, ReleaseAsset Apk);

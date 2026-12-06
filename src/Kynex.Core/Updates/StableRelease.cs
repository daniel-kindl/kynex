namespace Kynex.Core.Updates;

/// <summary>
/// A published stable release of the canonical repository that has all required assets at their official URLs. Its
/// metadata is not verified yet.
/// </summary>
/// <param name="Release">The published release.</param>
/// <param name="Version">The version from the tag.</param>
/// <param name="Apk">The one APK asset.</param>
/// <param name="Manifest">The manifest asset.</param>
/// <param name="Signature">The manifest signature asset.</param>
/// <param name="Ledger">The revocation ledger asset.</param>
public sealed record StableRelease(PublishedRelease Release, ReleaseVersion Version, ReleaseAsset Apk, ReleaseAsset Manifest, ReleaseAsset Signature, ReleaseAsset Ledger);

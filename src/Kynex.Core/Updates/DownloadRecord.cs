using System;

namespace Kynex.Core.Updates;

/// <summary>
/// The stored state of the one update download (UPD-001 step 5): the release identity, the expected size and SHA-256
/// from the signed manifest, the entity tag of the server and the bytes that are safely on disk. It holds only public
/// release metadata, never health data (R-054).
/// </summary>
/// <param name="Tag">The release tag.</param>
/// <param name="Version">The release version.</param>
/// <param name="VersionCode">The Android version code.</param>
/// <param name="ManifestDigest">The SHA-256 of the signed manifest, in lowercase hex.</param>
/// <param name="ApkName">The file name of the APK asset.</param>
/// <param name="ApkSize">The size of the APK from the manifest, in bytes.</param>
/// <param name="ApkSha256">The SHA-256 of the APK from the manifest, in lowercase hex.</param>
/// <param name="StartedAt">When the download started. A partial download expires a time after it.</param>
public sealed record DownloadRecord(
    string Tag,
    ReleaseVersion Version,
    int VersionCode,
    string ManifestDigest,
    string ApkName,
    long ApkSize,
    string ApkSha256,
    DateTimeOffset StartedAt)
{
    /// <summary>Gets the strong entity tag of the server for a resume, or null.</summary>
    public string? EntityTag { get; init; }

    /// <summary>Gets the bytes of the partial file that Kynex flushed to disk.</summary>
    public long PartialBytes { get; init; }

    /// <summary>
    /// Gets a value indicating whether the file has the size and the SHA-256 of the manifest. A verified file is the
    /// pending APK. It still needs the checks of the installer (invariant 13).
    /// </summary>
    public bool IsVerified { get; init; }

    /// <summary>Makes the record of a new download.</summary>
    /// <param name="manifest">The verified manifest.</param>
    /// <param name="now">The current instant.</param>
    /// <returns>The record, with no bytes.</returns>
    public static DownloadRecord Start(UpdateManifest manifest, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        return new DownloadRecord(
            manifest.Tag,
            manifest.Version,
            manifest.VersionCode,
            manifest.Digest,
            manifest.ApkName,
            manifest.ApkSize,
            manifest.ApkSha256,
            now);
    }

    /// <summary>Tells whether the record is for the release of a manifest.</summary>
    /// <param name="manifest">The verified manifest.</param>
    /// <returns>True when the manifest digest and the APK identity are the same.</returns>
    public bool IsFor(UpdateManifest manifest)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        return string.Equals(ManifestDigest, manifest.Digest, StringComparison.Ordinal)
            && string.Equals(ApkSha256, manifest.ApkSha256, StringComparison.Ordinal)
            && ApkSize == manifest.ApkSize
            && string.Equals(ApkName, manifest.ApkName, StringComparison.Ordinal);
    }
}

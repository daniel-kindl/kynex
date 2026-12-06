using System.Collections.Generic;

namespace Kynex.Tests.Updates;

/// <summary>The fields of a test manifest. The defaults make a valid manifest for the version.</summary>
/// <param name="Version">The version.</param>
/// <param name="VersionCode">The Android version code.</param>
/// <param name="Sequence">The metadata sequence.</param>
internal sealed record ManifestFields(string Version, int VersionCode, long Sequence)
{
    public IReadOnlyList<string> Abis { get; init; } = ["arm64-v8a", "x86_64"];

    public string ApkName { get; init; } = MetadataFixtures.ApkName(Version);

    public string ApkSha256 { get; init; } = MetadataFixtures.ApkSha256(Version);

    public long ApkSize { get; init; } = MetadataFixtures.ApkSize(Version);

    public string ApplicationId { get; init; } = MetadataFixtures.ApplicationId;

    public int MinSdk { get; init; } = 36;

    public string Repository { get; init; } = MetadataFixtures.Repository;

    public int SchemaVersion { get; init; } = 1;

    public string SigningCertificateSha256 { get; init; } = MetadataFixtures.CertificateSha256;

    public string Tag { get; init; } = "v" + Version;
}

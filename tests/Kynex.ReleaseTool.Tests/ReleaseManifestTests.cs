using System;
using System.IO;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Tests.Updates;
using Kynex.Infrastructure.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.ReleaseTool.Tests;

/// <summary>
/// AC-051 and AC-052: the signing job writes the manifest source of the signed APK. The owner signs it offline. The APK
/// must have one signer with the pinned certificate, the application ID, the version, and both ABIs.
/// </summary>
public sealed class ReleaseManifestTests : IDisposable
{
    private readonly Ed25519TestSigner _signer = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("kynex-release-manifest-").FullName;
    private readonly byte[] _apk = SyntheticApk.Bytes(4096);

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void TheManifestSourceIsCanonicalAndTheUpdaterAcceptsItWhenSigned()
    {
        ManifestDraft draft = Create(ReleaseSamples.Badging("dev.danielkindl.kynex", 13, "1.3.0"), ReleaseSamples.Signers(MetadataFixtures.CertificateSha256));

        Assert.Empty(draft.Problems);
        byte[] bytes = Assert.IsType<byte[]>(draft.Bytes);
        MetadataResult<UpdateManifest> read = UpdateManifest.Read(bytes, _signer.Sign(bytes), _signer.Trust, new Ed25519MetadataVerifier());
        UpdateManifest manifest = Assert.IsType<UpdateManifest>(read.Value);
        Assert.Equal("v1.3.0", manifest.Tag);
        Assert.Equal(13, manifest.VersionCode);
        Assert.Equal(5, manifest.Sequence);
        Assert.Equal("kynex-1.3.0.apk", manifest.ApkName);
        Assert.Equal(_apk.Length, manifest.ApkSize);
        Assert.Equal(SyntheticApk.Sha256(_apk), manifest.ApkSha256);
        Assert.Equal(36, manifest.MinSdk);
        Assert.Equal(["arm64-v8a", "x86_64"], manifest.Abis);
        Assert.Equal(MetadataFixtures.CertificateSha256, manifest.SigningCertificateSha256);
    }

    [Theory]
    [InlineData("dev.danielkindl.kynex.smoke", 13, "1.3.0", nameof(ReleaseProblem.ForeignApplication))]
    [InlineData("dev.danielkindl.kynex", 14, "1.3.0", nameof(ReleaseProblem.VersionMismatch))]
    [InlineData("dev.danielkindl.kynex", 13, "1.3.1", nameof(ReleaseProblem.VersionMismatch))]
    public void AnApkThatIsNotTheReleaseIsRefused(string packageName, long versionCode, string versionName, string expected)
    {
        ManifestDraft draft = Create(ReleaseSamples.Badging(packageName, versionCode, versionName), ReleaseSamples.Signers(MetadataFixtures.CertificateSha256));

        Assert.Null(draft.Bytes);
        Assert.Contains(Enum.Parse<ReleaseProblem>(expected), draft.Problems);
    }

    [Fact]
    public void AnApkForOneAbiIsNotUniversal()
    {
        ManifestDraft draft = Create(ReleaseSamples.Badging("dev.danielkindl.kynex", 13, "1.3.0", abis: "'arm64-v8a'"), ReleaseSamples.Signers(MetadataFixtures.CertificateSha256));

        Assert.Equal([ReleaseProblem.NotUniversal], draft.Problems);
    }

    [Fact]
    public void AnApkWithAnotherCertificateIsRefused()
    {
        ManifestDraft draft = Create(ReleaseSamples.Badging("dev.danielkindl.kynex", 13, "1.3.0"), ReleaseSamples.Signers(new string('d', 64)));

        Assert.Equal([ReleaseProblem.ForeignCertificate], draft.Problems);
    }

    [Fact]
    public void AnApkWithTwoSignersIsRefused()
    {
        ManifestDraft draft = Create(
            ReleaseSamples.Badging("dev.danielkindl.kynex", 13, "1.3.0"),
            ReleaseSamples.Signers(MetadataFixtures.CertificateSha256, new string('d', 64)));

        Assert.Equal([ReleaseProblem.NotOneSigner], draft.Problems);
    }

    [Fact]
    public void AnApkWithTheWrongFileNameIsRefused()
    {
        string path = Path.Combine(_folder, "app-release.apk");
        File.WriteAllBytes(path, _apk);

        ManifestDraft draft = ReleaseManifest.Create(
            ApkFile.Read(path),
            ApkBadging.Parse(ReleaseSamples.Badging("dev.danielkindl.kynex", 13, "1.3.0")),
            ApkSigners.Parse(ReleaseSamples.Signers(MetadataFixtures.CertificateSha256)),
            new ReleaseInput("1.3.0", 13, 5),
            _signer.Trust);

        Assert.Equal([ReleaseProblem.ApkName], draft.Problems);
    }

    [Fact]
    public void UnreadableBadgingIsRefused()
    {
        ManifestDraft draft = Create("not badging", ReleaseSamples.Signers(MetadataFixtures.CertificateSha256));

        Assert.Equal([ReleaseProblem.BadgingUnreadable], draft.Problems);
    }

    private ManifestDraft Create(string badging, string signers)
    {
        string path = Path.Combine(_folder, "kynex-1.3.0.apk");
        File.WriteAllBytes(path, _apk);
        return ReleaseManifest.Create(ApkFile.Read(path), ApkBadging.Parse(badging), ApkSigners.Parse(signers), new ReleaseInput("1.3.0", 13, 5), _signer.Trust);
    }
}

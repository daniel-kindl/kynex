using System;
using System.Collections.Generic;
using System.IO;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Tests.Updates;
using Kynex.Infrastructure.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.ReleaseTool.Tests;

/// <summary>
/// AC-051 and UPD-001 step 9: before the owner publishes a draft release, the check needs exactly one universal APK, the
/// signed manifest, its signature, the signed revocation ledger and release notes, and each value must agree with the APK
/// and the pins. The updater refuses an incomplete release, so the publisher refuses it first.
/// </summary>
public sealed class ReleaseCheckTests : IDisposable
{
    private const string TAG = "v1.3.0";
    private const string APK = "kynex-1.3.0.apk";
    private const string NOTES = "Synthetic notes.";

    private static readonly DateTimeOffset IssuedAt = new(2026, 12, 1, 9, 0, 0, TimeSpan.Zero);

    private readonly Ed25519TestSigner _signer = new();
    private readonly string _folder = Directory.CreateTempSubdirectory("kynex-release-check-").FullName;
    private readonly byte[] _apk = SyntheticApk.Bytes(4096);
    private string _badging = ReleaseSamples.Badging("dev.danielkindl.kynex", 13, "1.3.0");
    private string _signers = ReleaseSamples.Signers(MetadataFixtures.CertificateSha256);

    public ReleaseCheckTests()
    {
        File.WriteAllBytes(Path.Combine(_folder, APK), _apk);
        WriteManifest(SyntheticApk.Fields(_apk, "1.3.0", 13, 5) with { ApkName = APK }, _signer);
        File.WriteAllBytes(Path.Combine(_folder, ReleaseCatalog.LedgerAssetName), _signer.SignedEnvelope(new LedgerFields(2, IssuedAt)));
    }

    public void Dispose()
    {
        Directory.Delete(_folder, recursive: true);
    }

    [Fact]
    public void ACompleteReleasePasses()
    {
        Assert.Empty(Run());
    }

    [Theory]
    [InlineData("kynex-manifest.json")]
    [InlineData("kynex-manifest.json.sig")]
    [InlineData("kynex-revocations.json")]
    public void AMissingMetadataAssetFails(string name)
    {
        File.Delete(Path.Combine(_folder, name));

        Assert.Contains(ReleaseProblem.MissingAsset, Run());
    }

    [Fact]
    public void ALeftOverManifestSourceFails()
    {
        File.WriteAllText(Path.Combine(_folder, "manifest-source.json"), "{}");

        Assert.Equal([ReleaseProblem.ExtraAsset], Run());
    }

    [Fact]
    public void ASecondApkFails()
    {
        File.WriteAllBytes(Path.Combine(_folder, "kynex-1.3.0-arm64.apk"), _apk);

        Assert.Contains(ReleaseProblem.NotOneApk, Run());
    }

    [Fact]
    public void NoApkFails()
    {
        File.Delete(Path.Combine(_folder, APK));

        Assert.Contains(ReleaseProblem.NotOneApk, Run());
    }

    [Fact]
    public void AManifestSignedWithAnotherKeyFails()
    {
        WriteManifest(SyntheticApk.Fields(_apk, "1.3.0", 13, 5) with { ApkName = APK }, new Ed25519TestSigner());

        Assert.Equal([ReleaseProblem.ManifestInvalid], Run());
    }

    [Fact]
    public void AChangedApkFails()
    {
        byte[] changed = (byte[])_apk.Clone();
        changed[100] ^= 0xFF;
        File.WriteAllBytes(Path.Combine(_folder, APK), changed);

        Assert.Equal([ReleaseProblem.ApkMismatch], Run());
    }

    [Fact]
    public void AnotherTagFails()
    {
        Assert.Equal([ReleaseProblem.TagMismatch], Run("v1.3.1"));
    }

    [Fact]
    public void AnApkWithAnotherCertificateFails()
    {
        _signers = ReleaseSamples.Signers(new string('d', 64));

        Assert.Equal([ReleaseProblem.ForeignCertificate], Run());
    }

    [Fact]
    public void AnApkWithTwoSignersFails()
    {
        _signers = ReleaseSamples.Signers(MetadataFixtures.CertificateSha256, MetadataFixtures.CertificateSha256);

        Assert.Equal([ReleaseProblem.NotOneSigner], Run());
    }

    [Theory]
    [InlineData("dev.danielkindl.kynex", 14, "1.3.0", 36, "'arm64-v8a' 'x86_64'")]
    [InlineData("dev.danielkindl.kynex", 13, "1.3.1", 36, "'arm64-v8a' 'x86_64'")]
    [InlineData("dev.danielkindl.kynex", 13, "1.3.0", 37, "'arm64-v8a' 'x86_64'")]
    [InlineData("dev.danielkindl.kynex", 13, "1.3.0", 36, "'arm64-v8a'")]
    [InlineData("dev.danielkindl.kynex.smoke", 13, "1.3.0", 36, "'arm64-v8a' 'x86_64'")]
    public void AnApkThatDoesNotAgreeWithTheManifestFails(string packageName, long versionCode, string versionName, int minSdk, string abis)
    {
        _badging = ReleaseSamples.Badging(packageName, versionCode, versionName, minSdk, abis);

        Assert.Equal([ReleaseProblem.ManifestMismatch], Run());
    }

    [Fact]
    public void UnreadableBadgingFails()
    {
        _badging = string.Empty;

        Assert.Equal([ReleaseProblem.BadgingUnreadable], Run());
    }

    [Fact]
    public void ALedgerThatRevokesTheReleaseFails()
    {
        File.WriteAllBytes(
            Path.Combine(_folder, ReleaseCatalog.LedgerAssetName),
            _signer.SignedEnvelope(new LedgerFields(2, IssuedAt) { Versions = ["1.3.0"] }));

        Assert.Equal([ReleaseProblem.Revoked], Run());
    }

    [Fact]
    public void ALedgerSignedWithAnotherKeyFails()
    {
        File.WriteAllBytes(Path.Combine(_folder, ReleaseCatalog.LedgerAssetName), new Ed25519TestSigner().SignedEnvelope(new LedgerFields(2, IssuedAt)));

        Assert.Equal([ReleaseProblem.LedgerInvalid], Run());
    }

    [Theory]
    [InlineData("")]
    [InlineData("  \n")]
    public void NoReleaseNotesFail(string notes)
    {
        Assert.Equal([ReleaseProblem.NoReleaseNotes], Run(notes: notes));
    }

    private IReadOnlyList<ReleaseProblem> Run(string tag = TAG, string notes = NOTES)
    {
        return ReleaseCheck.Run(new ReleaseDraft(_folder, tag, notes), ApkBadging.Parse(_badging), ApkSigners.Parse(_signers), _signer.Trust, new Ed25519MetadataVerifier());
    }

    private void WriteManifest(ManifestFields fields, Ed25519TestSigner signer)
    {
        byte[] manifest = MetadataFixtures.Manifest(fields);
        File.WriteAllBytes(Path.Combine(_folder, ReleaseCatalog.ManifestAssetName), manifest);
        File.WriteAllBytes(Path.Combine(_folder, ReleaseCatalog.SignatureAssetName), signer.Sign(manifest));
    }
}

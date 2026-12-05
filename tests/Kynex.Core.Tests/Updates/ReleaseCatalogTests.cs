using System;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

public sealed class ReleaseCatalogTests
{
    private static readonly DateTimeOffset IssuedAt = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
    private readonly FakeMetadataSigner _signer = new();

    [Fact]
    public void OrdersStableReleasesByVersionAndNotByResponseOrder()
    {
        ReleaseCatalogResult result = ReleaseCatalog.Read(
            [ReleaseFixtures.Complete("1.9.0"), ReleaseFixtures.Complete("1.10.0"), ReleaseFixtures.Complete("1.2.0")],
            _signer.Trust);

        Assert.Equal(["v1.10.0", "v1.9.0", "v1.2.0"], result.Candidates.Tags());
        Assert.Empty(result.Rejected);
        Assert.Equal(ReleaseVersion.Parse("1.10.0"), result.Candidates[0].Version);
        Assert.Equal(MetadataFixtures.ApkName("1.10.0"), result.Candidates[0].Apk.Name);
        Assert.Equal(ReleaseCatalog.ManifestAssetName, result.Candidates[0].Manifest.Name);
        Assert.Equal(ReleaseCatalog.SignatureAssetName, result.Candidates[0].Signature.Name);
        Assert.Equal(ReleaseCatalog.LedgerAssetName, result.Candidates[0].Ledger.Name);
    }

    [Fact]
    public void IgnoresDraftsAndPreReleases()
    {
        ReleaseCatalogResult result = ReleaseCatalog.Read(
            [ReleaseFixtures.Complete("2.0.0") with { IsDraft = true }, ReleaseFixtures.Complete("1.5.0") with { IsPrerelease = true }, ReleaseFixtures.Complete("1.2.0")],
            _signer.Trust);

        Assert.Equal(["v1.2.0"], result.Candidates.Tags());
        Assert.Equal([new RejectedRelease("v2.0.0", ReleaseRejection.NotStable), new RejectedRelease("v1.5.0", ReleaseRejection.NotStable)], result.Rejected);
    }

    [Theory]
    [InlineData("1.2.0")]
    [InlineData("V1.2.0")]
    [InlineData("v1.2")]
    [InlineData("v1.2.0-rc.1")]
    [InlineData("v01.2.0")]
    [InlineData("release-1.2.0")]
    public void IgnoresATagThatIsNotAStrictStableVersion(string tag)
    {
        ReleaseCatalogResult result = ReleaseCatalog.Read([ReleaseFixtures.Complete("1.2.0", tag)], _signer.Trust);

        Assert.Empty(result.Candidates);
        Assert.Equal([new RejectedRelease(tag, ReleaseRejection.InvalidTag)], result.Rejected);
    }

    [Theory]
    [InlineData("https://api.github.com/repos/someone/kynex/releases/1")]
    [InlineData("https://api.github.com/repos/daniel-kindl/kynex-fork/releases/1")]
    [InlineData("http://api.github.com/repos/daniel-kindl/kynex/releases/1")]
    [InlineData("https://api.github.com.example.com/repos/daniel-kindl/kynex/releases/1")]
    public void IgnoresAReleaseOfAForeignRepository(string releaseAddress)
    {
        PublishedRelease release = ReleaseFixtures.Complete("1.2.0") with { ApiUri = new Uri(releaseAddress) };

        Assert.Equal([new RejectedRelease("v1.2.0", ReleaseRejection.ForeignRepository)], ReleaseCatalog.Read([release], _signer.Trust).Rejected);
    }

    [Theory]
    [InlineData("kynex-manifest.json")]
    [InlineData("kynex-manifest.json.sig")]
    [InlineData("kynex-revocations.json")]
    [InlineData("kynex-1.2.0.apk")]
    public void IgnoresAReleaseWithAMissingAsset(string name)
    {
        PublishedRelease release = ReleaseFixtures.Complete("1.2.0").WithoutAsset(name);

        Assert.Equal([new RejectedRelease("v1.2.0", ReleaseRejection.Incomplete)], ReleaseCatalog.Read([release], _signer.Trust).Rejected);
    }

    [Fact]
    public void IgnoresAReleaseWithTwoApks()
    {
        PublishedRelease release = ReleaseFixtures.Complete("1.2.0").WithAsset(ReleaseFixtures.Asset("v1.2.0", "kynex-1.2.0-arm64.APK", 10, digest: null));

        Assert.Equal([new RejectedRelease("v1.2.0", ReleaseRejection.Incomplete)], ReleaseCatalog.Read([release], _signer.Trust).Rejected);
    }

    [Fact]
    public void IgnoresAReleaseWithAnAssetThatIsNotUploaded()
    {
        PublishedRelease release = ReleaseFixtures.Complete("1.2.0").ChangeAsset(ReleaseCatalog.ManifestAssetName, asset => asset with { IsUploaded = false });

        Assert.Equal([new RejectedRelease("v1.2.0", ReleaseRejection.AssetNotUploaded)], ReleaseCatalog.Read([release], _signer.Trust).Rejected);
    }

    [Theory]
    [InlineData("https://example.com/daniel-kindl/kynex/releases/download/v1.2.0/kynex-manifest.json")]
    [InlineData("https://github.com/someone/kynex/releases/download/v1.2.0/kynex-manifest.json")]
    [InlineData("https://github.com/daniel-kindl/kynex/releases/download/v1.1.0/kynex-manifest.json")]
    [InlineData("http://github.com/daniel-kindl/kynex/releases/download/v1.2.0/kynex-manifest.json")]
    [InlineData("https://github.com/daniel-kindl/kynex/releases/download/v1.2.0/other.json")]
    public void IgnoresAReleaseWithAForeignAssetAddress(string assetAddress)
    {
        PublishedRelease release = ReleaseFixtures.Complete("1.2.0").ChangeAsset(ReleaseCatalog.ManifestAssetName, asset => asset with { DownloadUri = new Uri(assetAddress) });

        Assert.Equal([new RejectedRelease("v1.2.0", ReleaseRejection.ForeignAsset)], ReleaseCatalog.Read([release], _signer.Trust).Rejected);
    }

    [Fact]
    public void AcceptsAManifestThatMatchesTheRelease()
    {
        ReleaseVerdict verdict = Evaluate("1.2.0", new ManifestFields("1.2.0", 12, 7));

        Assert.Null(verdict.Rejection);
        Assert.Equal(12, verdict.Manifest!.VersionCode);
    }

    [Fact]
    public void RejectsAManifestOfAnotherRelease()
    {
        Assert.Equal(ReleaseRejection.ConflictingMetadata, Evaluate("1.2.0", new ManifestFields("1.3.0", 12, 7)).Rejection);
    }

    [Theory]
    [InlineData("name")]
    [InlineData("size")]
    [InlineData("digest")]
    public void RejectsAnApkAssetThatDoesNotMatchTheManifest(string field)
    {
        ManifestFields fields = field switch
        {
            "name" => new ManifestFields("1.2.0", 12, 7) { ApkName = "kynex-other.apk" },
            "size" => new ManifestFields("1.2.0", 12, 7) { ApkSize = 5 },
            _ => new ManifestFields("1.2.0", 12, 7) { ApkSha256 = new string('e', 64) },
        };

        Assert.Equal(ReleaseRejection.AssetMismatch, Evaluate("1.2.0", fields).Rejection);
    }

    [Fact]
    public void AcceptsAnApkAssetWithNoGitHubDigest()
    {
        PublishedRelease release = ReleaseFixtures.Complete("1.2.0").ChangeAsset(MetadataFixtures.ApkName("1.2.0"), asset => asset with { Digest = null });

        Assert.Null(Evaluate(release, new ManifestFields("1.2.0", 12, 7), Context()).Rejection);
    }

    [Fact]
    public void RejectsAnUnsignedRelease()
    {
        StableRelease stable = Stable(ReleaseFixtures.Complete("1.2.0"));
        byte[] manifest = MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 7));

        ReleaseVerdict verdict = ReleaseCatalog.Evaluate(stable, UpdateManifest.Read(manifest, [], _signer.Trust, _signer), Context());

        Assert.Equal(ReleaseRejection.InvalidSignature, verdict.Rejection);
    }

    [Fact]
    public void RejectsARevokedVersion()
    {
        ReleaseContext context = Context(ledger: Ledger(new LedgerFields(2, IssuedAt) { Versions = ["1.2.0"] }));

        Assert.Equal(ReleaseRejection.Revoked, Evaluate(ReleaseFixtures.Complete("1.2.0"), new ManifestFields("1.2.0", 12, 7), context).Rejection);
    }

    [Fact]
    public void RejectsARevokedApkHash()
    {
        ReleaseContext context = Context(ledger: Ledger(new LedgerFields(2, IssuedAt) { ApkSha256 = [MetadataFixtures.ApkSha256("1.2.0")] }));

        Assert.Equal(ReleaseRejection.Revoked, Evaluate(ReleaseFixtures.Complete("1.2.0"), new ManifestFields("1.2.0", 12, 7), context).Rejection);
    }

    [Theory]
    [InlineData("1.0.0", 12)]
    [InlineData("0.9.0", 12)]
    [InlineData("1.2.0", 10)]
    [InlineData("1.2.0", 9)]
    public void RejectsAReleaseThatIsNotNewerInVersionAndVersionCode(string version, int versionCode)
    {
        ReleaseContext context = Context(installed: ReleaseFixtures.Installed("1.0.0", 10));

        Assert.Equal(ReleaseRejection.NotNewer, Evaluate(ReleaseFixtures.Complete(version), new ManifestFields(version, versionCode, 7), context).Rejection);
    }

    [Fact]
    public void RejectsAnIncompatibleSdkOrAbi()
    {
        ReleaseContext oldSdk = Context(installed: ReleaseFixtures.Installed() with { SdkLevel = 36 });
        ReleaseContext otherAbi = Context(installed: ReleaseFixtures.Installed() with { Abis = ["armeabi-v7a"] });

        Assert.Equal(ReleaseRejection.Incompatible, Evaluate(ReleaseFixtures.Complete("1.2.0"), new ManifestFields("1.2.0", 12, 7) { MinSdk = 37 }, oldSdk).Rejection);
        Assert.Equal(ReleaseRejection.Incompatible, Evaluate(ReleaseFixtures.Complete("1.2.0"), new ManifestFields("1.2.0", 12, 7), otherAbi).Rejection);
    }

    [Fact]
    public void RejectsAManifestWithALowerSequenceForTheTrustedVersion()
    {
        ReleaseContext context = Context(trusted: new TrustedManifest(8, ReleaseVersion.Parse("1.2.0")!, new string('0', 64)));

        Assert.Equal(ReleaseRejection.Replayed, Evaluate("1.2.0", new ManifestFields("1.2.0", 12, 7), context).Rejection);
    }

    [Fact]
    public void RejectsOtherManifestBytesWithTheTrustedSequence()
    {
        ReleaseContext context = Context(trusted: new TrustedManifest(7, ReleaseVersion.Parse("1.2.0")!, new string('0', 64)));

        Assert.Equal(ReleaseRejection.ConflictingMetadata, Evaluate("1.2.0", new ManifestFields("1.2.0", 12, 7), context).Rejection);
    }

    [Fact]
    public void AcceptsTheTrustedManifestAgain()
    {
        byte[] manifest = MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 7));
        ReleaseContext context = Context(trusted: new TrustedManifest(7, ReleaseVersion.Parse("1.2.0")!, MetadataTextDigest(manifest)));

        Assert.Null(Evaluate("1.2.0", new ManifestFields("1.2.0", 12, 7), context).Rejection);
    }

    [Theory]
    [InlineData("1.3.0", 7)]
    [InlineData("1.3.0", 6)]
    [InlineData("1.1.0", 9)]
    [InlineData("1.1.0", 7)]
    public void RejectsASequenceThatIsNotInTheOrderOfTheVersions(string version, long sequence)
    {
        ReleaseContext context = Context(trusted: new TrustedManifest(7, ReleaseVersion.Parse("1.2.0")!, new string('0', 64)));

        Assert.Equal(ReleaseRejection.ConflictingMetadata, Evaluate(version, new ManifestFields(version, 13, sequence), context).Rejection);
    }

    [Theory]
    [InlineData("1.3.0", 8)]
    [InlineData("1.1.0", 6)]
    public void AcceptsASequenceInTheOrderOfTheVersions(string version, long sequence)
    {
        ReleaseContext context = Context(trusted: new TrustedManifest(7, ReleaseVersion.Parse("1.2.0")!, new string('0', 64)));

        Assert.Null(Evaluate(version, new ManifestFields(version, 13, sequence), context).Rejection);
    }

    [Fact]
    public void TheTrustedManifestMovesOnlyToAHigherSequence()
    {
        TrustedManifest trusted = new(7, ReleaseVersion.Parse("1.2.0")!, new string('0', 64));
        UpdateManifest higher = Read(new ManifestFields("1.3.0", 13, 8));
        UpdateManifest lower = Read(new ManifestFields("1.1.0", 11, 6));

        Assert.Equal(8, TrustedManifest.Advance(trusted, higher).Sequence);
        Assert.Same(trusted, TrustedManifest.Advance(trusted, lower));
        Assert.Equal(6, TrustedManifest.Advance(trusted: null, lower).Sequence);
    }

    private static string MetadataTextDigest(byte[] bytes)
    {
        return Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes));
    }

    private ReleaseVerdict Evaluate(string releaseVersion, ManifestFields fields, ReleaseContext? context = null)
    {
        return Evaluate(ReleaseFixtures.Complete(releaseVersion), fields, context ?? Context());
    }

    private ReleaseVerdict Evaluate(PublishedRelease release, ManifestFields fields, ReleaseContext context)
    {
        byte[] manifest = MetadataFixtures.Manifest(fields);
        return ReleaseCatalog.Evaluate(Stable(release), UpdateManifest.Read(manifest, _signer.Sign(manifest), _signer.Trust, _signer), context);
    }

    private StableRelease Stable(PublishedRelease release)
    {
        return Assert.Single(ReleaseCatalog.Read([release], _signer.Trust).Candidates);
    }

    private UpdateManifest Read(ManifestFields fields)
    {
        byte[] manifest = MetadataFixtures.Manifest(fields);
        return UpdateManifest.Read(manifest, _signer.Sign(manifest), _signer.Trust, _signer).Value!;
    }

    private RevocationLedger Ledger(LedgerFields fields)
    {
        return RevocationLedger.Read(_signer.SignedEnvelope(fields), _signer.Trust, _signer).Value!;
    }

    private static ReleaseContext Context(InstalledRelease? installed = null, TrustedManifest? trusted = null, RevocationLedger? ledger = null)
    {
        return new ReleaseContext(installed ?? ReleaseFixtures.Installed(), TrustedManifest: trusted, Ledger: ledger);
    }
}

using System;
using System.Text;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

public sealed class UpdateManifestTests
{
    private readonly FakeMetadataSigner _signer = new();

    [Fact]
    public void ReadsASignedManifest()
    {
        byte[] bytes = MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 7));

        MetadataResult<UpdateManifest> result = UpdateManifest.Read(bytes, _signer.Sign(bytes), _signer.Trust, _signer);

        Assert.Null(result.Rejection);
        UpdateManifest manifest = result.Value!;
        Assert.Equal(ReleaseVersion.Parse("1.2.0"), manifest.Version);
        Assert.Equal("v1.2.0", manifest.Tag);
        Assert.Equal(12, manifest.VersionCode);
        Assert.Equal(7, manifest.Sequence);
        Assert.Equal(36, manifest.MinSdk);
        Assert.Equal(["arm64-v8a", "x86_64"], manifest.Abis);
        Assert.Equal("kynex-1.2.0.apk", manifest.ApkName);
        Assert.Equal(MetadataFixtures.ApkSize("1.2.0"), manifest.ApkSize);
        Assert.Equal(MetadataFixtures.ApkSha256("1.2.0"), manifest.ApkSha256);
        Assert.Equal(MetadataFixtures.CertificateSha256, manifest.SigningCertificateSha256);
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(bytes)), manifest.Digest);
    }

    [Fact]
    public void RejectsAChangedByte()
    {
        byte[] bytes = MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 7));
        byte[] signature = _signer.Sign(bytes);
        byte[] changed = Encoding.ASCII.GetBytes(Encoding.ASCII.GetString(bytes).Replace("\"versionCode\":12", "\"versionCode\":13", StringComparison.Ordinal));

        MetadataResult<UpdateManifest> result = UpdateManifest.Read(changed, signature, _signer.Trust, _signer);

        Assert.Equal(ReleaseRejection.InvalidSignature, result.Rejection);
        Assert.Null(result.Value);
    }

    [Fact]
    public void RejectsAChangedSignature()
    {
        byte[] bytes = MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 7));
        byte[] signature = _signer.Sign(bytes);
        signature[10] ^= 0x01;

        Assert.Equal(ReleaseRejection.InvalidSignature, UpdateManifest.Read(bytes, signature, _signer.Trust, _signer).Rejection);
    }

    [Fact]
    public void RejectsASignatureOfAnotherKey()
    {
        byte[] bytes = MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 7));
        FakeMetadataSigner other = new(seed: 2);

        Assert.Equal(ReleaseRejection.InvalidSignature, UpdateManifest.Read(bytes, other.Sign(bytes), _signer.Trust, _signer).Rejection);
    }

    [Fact]
    public void RejectsAnEmptySignature()
    {
        byte[] bytes = MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 7));

        Assert.Equal(ReleaseRejection.InvalidSignature, UpdateManifest.Read(bytes, [], _signer.Trust, _signer).Rejection);
    }

    [Fact]
    public void RejectsAnOversizedManifestBeforeItReadsIt()
    {
        byte[] bytes = new byte[UpdateManifest.MaxBytes + 1];

        Assert.Equal(ReleaseRejection.Oversized, UpdateManifest.Read(bytes, _signer.Sign(bytes), _signer.Trust, _signer).Rejection);
    }

    [Fact]
    public void RejectsASignedManifestThatIsNotCanonical()
    {
        byte[] bytes = Encoding.ASCII.GetBytes(Encoding.ASCII.GetString(MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 7))).Replace(",", ", ", StringComparison.Ordinal));

        Assert.Equal(ReleaseRejection.NotCanonical, UpdateManifest.Read(bytes, _signer.Sign(bytes), _signer.Trust, _signer).Rejection);
    }

    [Fact]
    public void RejectsAnUnknownSchemaVersion()
    {
        byte[] bytes = MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 7) { SchemaVersion = 2 });

        Assert.Equal(ReleaseRejection.UnknownSchema, UpdateManifest.Read(bytes, _signer.Sign(bytes), _signer.Trust, _signer).Rejection);
    }

    [Theory]
    [InlineData("{}")]
    [InlineData(/*lang=json*/ "{'schemaVersion':1}")]
    [InlineData(/*lang=json*/ "{'schemaVersion':'1'}")]
    public void RejectsAManifestWithMissingFields(string json)
    {
        byte[] bytes = TestJson.Bytes(json);

        Assert.Equal(ReleaseRejection.Malformed, UpdateManifest.Read(bytes, _signer.Sign(bytes), _signer.Trust, _signer).Rejection);
    }

    [Fact]
    public void RejectsAnExtraField()
    {
        string json = Encoding.ASCII.GetString(MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 7)));
        byte[] bytes = Encoding.ASCII.GetBytes(json.Replace("\"versionCode\":12}", "\"versionCode\":12,\"zz\":1}", StringComparison.Ordinal));

        Assert.Equal(ReleaseRejection.Malformed, UpdateManifest.Read(bytes, _signer.Sign(bytes), _signer.Trust, _signer).Rejection);
    }

    [Theory]
    [InlineData("two part version")]
    [InlineData("pre-release version")]
    [InlineData("version code zero")]
    [InlineData("version code over the Android limit")]
    [InlineData("sequence zero")]
    [InlineData("min SDK 35")]
    [InlineData("no ABI")]
    [InlineData("duplicate ABI")]
    [InlineData("unknown ABI")]
    [InlineData("not an APK name")]
    [InlineData("APK name with a path")]
    [InlineData("APK name with no stem")]
    [InlineData("APK size zero")]
    [InlineData("APK size over the limit")]
    [InlineData("short APK hash")]
    [InlineData("uppercase APK hash")]
    [InlineData("certificate not hex")]
    public void RejectsAMalformedField(string fault)
    {
        ManifestFields fields = fault switch
        {
            "two part version" => new ManifestFields("1.2", 12, 7) { Tag = "v1.2" },
            "pre-release version" => new ManifestFields("1.2.0-beta", 12, 7) { Tag = "v1.2.0-beta" },
            "version code zero" => new ManifestFields("1.2.0", 0, 7),
            "version code over the Android limit" => new ManifestFields("1.2.0", 2_100_000_001, 7),
            "sequence zero" => new ManifestFields("1.2.0", 12, 0),
            "min SDK 35" => new ManifestFields("1.2.0", 12, 7) { MinSdk = 35 },
            "no ABI" => new ManifestFields("1.2.0", 12, 7) { Abis = [] },
            "duplicate ABI" => new ManifestFields("1.2.0", 12, 7) { Abis = ["arm64-v8a", "arm64-v8a"] },
            "unknown ABI" => new ManifestFields("1.2.0", 12, 7) { Abis = ["mips"] },
            "not an APK name" => new ManifestFields("1.2.0", 12, 7) { ApkName = "kynex.zip" },
            "APK name with a path" => new ManifestFields("1.2.0", 12, 7) { ApkName = "../kynex.apk" },
            "APK name with no stem" => new ManifestFields("1.2.0", 12, 7) { ApkName = ".apk" },
            "APK size zero" => new ManifestFields("1.2.0", 12, 7) { ApkSize = 0 },
            "APK size over the limit" => new ManifestFields("1.2.0", 12, 7) { ApkSize = UpdateManifest.MaxApkBytes + 1 },
            "short APK hash" => new ManifestFields("1.2.0", 12, 7) { ApkSha256 = new string('a', 63) },
            "uppercase APK hash" => new ManifestFields("1.2.0", 12, 7) { ApkSha256 = new string('A', 64) },
            _ => new ManifestFields("1.2.0", 12, 7) { SigningCertificateSha256 = new string('g', 64) },
        };

        byte[] bytes = MetadataFixtures.Manifest(fields);

        Assert.Equal(ReleaseRejection.Malformed, UpdateManifest.Read(bytes, _signer.Sign(bytes), _signer.Trust, _signer).Rejection);
    }

    [Theory]
    [InlineData("v1.2.1")]
    [InlineData("1.2.0")]
    [InlineData("V1.2.0")]
    public void RejectsATagThatDoesNotMatchTheVersion(string tag)
    {
        byte[] bytes = MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 7) { Tag = tag });

        Assert.Equal(ReleaseRejection.ConflictingMetadata, UpdateManifest.Read(bytes, _signer.Sign(bytes), _signer.Trust, _signer).Rejection);
    }

    [Fact]
    public void RejectsAForeignRepository()
    {
        byte[] bytes = MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 7) { Repository = "someone/kynex" });

        Assert.Equal(ReleaseRejection.ForeignRepository, UpdateManifest.Read(bytes, _signer.Sign(bytes), _signer.Trust, _signer).Rejection);
    }

    [Fact]
    public void RejectsAForeignApplicationId()
    {
        byte[] bytes = MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 7) { ApplicationId = "dev.danielkindl.kynex.smoke" });

        Assert.Equal(ReleaseRejection.ForeignApplication, UpdateManifest.Read(bytes, _signer.Sign(bytes), _signer.Trust, _signer).Rejection);
    }

    [Fact]
    public void RejectsAForeignApkCertificate()
    {
        byte[] bytes = MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 7) { SigningCertificateSha256 = new string('d', 64) });

        Assert.Equal(ReleaseRejection.ForeignCertificate, UpdateManifest.Read(bytes, _signer.Sign(bytes), _signer.Trust, _signer).Rejection);
    }
}

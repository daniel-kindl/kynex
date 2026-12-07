using Xunit;

namespace Kynex.ReleaseTool.Tests;

/// <summary>AC-051 and AC-052: the release tool reads the APK facts from the output of aapt2 and apksigner.</summary>
public sealed class ApkToolOutputTests
{
    [Fact]
    public void TheBadgingGivesThePackageTheVersionTheMinSdkAndTheAbis()
    {
        ApkBadging? badging = ApkBadging.Parse(ReleaseSamples.Badging("dev.danielkindl.kynex", 7, "1.2.0"));

        Assert.NotNull(badging);
        Assert.Equal("dev.danielkindl.kynex", badging.PackageName);
        Assert.Equal(7, badging.VersionCode);
        Assert.Equal("1.2.0", badging.VersionName);
        Assert.Equal(36, badging.MinSdk);
        Assert.Equal(["arm64-v8a", "x86_64"], badging.Abis);
    }

    [Theory]
    [InlineData("")]
    [InlineData("minSdkVersion:'36'\nnative-code: 'arm64-v8a'\n")]
    [InlineData("package: name='dev.danielkindl.kynex' versionCode='x' versionName='1.2.0'\nminSdkVersion:'36'\nnative-code: 'arm64-v8a'\n")]
    [InlineData("package: name='dev.danielkindl.kynex' versionCode='7' versionName='1.2.0'\nnative-code: 'arm64-v8a'\n")]
    [InlineData("package: name='dev.danielkindl.kynex' versionCode='7' versionName='1.2.0'\nminSdkVersion:'36'\n")]
    public void IncompleteBadgingIsUnreadable(string text)
    {
        Assert.Null(ApkBadging.Parse(text));
    }

    [Fact]
    public void TheSignerOutputGivesEachCertificateDigestInLowercase()
    {
        string first = new('A', 64);
        string second = new('b', 64);

        Assert.Equal([new string('a', 64), second], ApkSigners.Parse(ReleaseSamples.Signers(first, second)));
    }

    [Fact]
    public void TheBuildTools37SignerOutputGivesTheCertificateDigest()
    {
        // apksigner 37.0.0 names the scheme in place of "Signer #1".
        string text = "V3.0 Signer: certificate DN: CN=Kynex Dry Run, O=Synthetic\n"
            + "V3.0 Signer: certificate SHA-256 digest: " + new string('B', 64) + "\n"
            + "V3.0 Signer: certificate SHA-1 digest: " + new string('b', 40) + "\n"
            + "V3.0 Signer: certificate MD5 digest: " + new string('b', 32) + "\n";

        Assert.Equal([new string('b', 64)], ApkSigners.Parse(text));
    }

    [Fact]
    public void TheBuildTools37OutputWithTwoSignersGivesBothDigests()
    {
        string text = "V3.0 Signer: certificate SHA-256 digest: " + new string('a', 64) + "\n"
            + "V3.1 Signer: certificate SHA-256 digest: " + new string('c', 64) + "\n";

        Assert.Equal([new string('a', 64), new string('c', 64)], ApkSigners.Parse(text));
    }

    [Fact]
    public void ASignerOutputWithNoDigestHasNoCertificate()
    {
        Assert.Empty(ApkSigners.Parse("Verifies\nVerified using v2 scheme (APK Signature Scheme v2): true\n"));
    }
}

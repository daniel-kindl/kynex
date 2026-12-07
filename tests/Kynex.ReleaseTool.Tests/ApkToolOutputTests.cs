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
        // The real output of apksigner 37.0.0 for an APK with two signers and no v3 signature.
        string text = Lines(
            "V2 Signer #1: certificate DN: CN=Sample one, O=Synthetic",
            "V2 Signer #1: certificate SHA-256 digest: 5758966536cd048967e0eebda4d6766e18ba8f1ae155c17be6105086dbba09ab",
            "V2 Signer #1: certificate SHA-1 digest: ad4492e346c41fdc236a5b7b8f85e8bacf36b5ee",
            "V2 Signer #1: certificate MD5 digest: ccec2ae8f7faacb37b6901a4c86ca113",
            "V2 Signer #2: certificate DN: CN=Sample two, O=Synthetic",
            "V2 Signer #2: certificate SHA-256 digest: 0d9474ba89b92e39f8f821bd3a8200d4fd5d06acf4fb40481c6a1011f0e5ea99",
            "V2 Signer #2: certificate SHA-1 digest: ca425387d29185bcdbe1696c2aa5e6c47b5df880",
            "V2 Signer #2: certificate MD5 digest: 1bf34b984574c57a617848ce108e2281");

        Assert.Equal(
            ["5758966536cd048967e0eebda4d6766e18ba8f1ae155c17be6105086dbba09ab", "0d9474ba89b92e39f8f821bd3a8200d4fd5d06acf4fb40481c6a1011f0e5ea99"],
            ApkSigners.Parse(text));
    }

    [Fact]
    public void TheBuildTools37SourceStampIsNotASigner()
    {
        // The real output of apksigner 37.0.0 for an APK with one signer and a source stamp.
        string text = Lines(
            "V3.0 Signer: certificate DN: CN=Sample one, O=Synthetic",
            "V3.0 Signer: certificate SHA-256 digest: 5758966536cd048967e0eebda4d6766e18ba8f1ae155c17be6105086dbba09ab",
            "V3.0 Signer: certificate SHA-1 digest: ad4492e346c41fdc236a5b7b8f85e8bacf36b5ee",
            "V3.0 Signer: certificate MD5 digest: ccec2ae8f7faacb37b6901a4c86ca113",
            "Source Stamp Signer: certificate DN: CN=Sample two, O=Synthetic",
            "Source Stamp Signer: certificate SHA-256 digest: 0d9474ba89b92e39f8f821bd3a8200d4fd5d06acf4fb40481c6a1011f0e5ea99",
            "Source Stamp Signer: certificate SHA-1 digest: ca425387d29185bcdbe1696c2aa5e6c47b5df880",
            "Source Stamp Signer: certificate MD5 digest: 1bf34b984574c57a617848ce108e2281");

        Assert.Equal(["5758966536cd048967e0eebda4d6766e18ba8f1ae155c17be6105086dbba09ab"], ApkSigners.Parse(text));
    }

    [Fact]
    public void TheBuildTools37RotatedSignersGiveNoSigner()
    {
        // apksigner 37.0.0 adds the SDK range to the signers of a rotated key. Kynex never rotates its key, so the tool
        // reads no signer and refuses the APK, as with build-tools 36.
        string text = Lines(
            "V3.1 Signer: (minSdkVersion=33, maxSdkVersion=2147483647) certificate SHA-256 digest: 0d9474ba89b92e39f8f821bd3a8200d4fd5d06acf4fb40481c6a1011f0e5ea99",
            "V3.0 Signer: (minSdkVersion=24, maxSdkVersion=32) certificate SHA-256 digest: 5758966536cd048967e0eebda4d6766e18ba8f1ae155c17be6105086dbba09ab");

        Assert.Empty(ApkSigners.Parse(text));
    }

    [Fact]
    public void ASignerOutputWithNoDigestHasNoCertificate()
    {
        Assert.Empty(ApkSigners.Parse("Verifies\nVerified using v2 scheme (APK Signature Scheme v2): true\n"));
    }

    private static string Lines(params string[] lines)
    {
        return string.Join('\n', lines) + "\n";
    }
}

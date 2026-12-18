using System;
using Kynex.Core.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

/// <summary>R20: Kynex offers only a stable vX.Y.Z release with a higher version code and exactly one matching APK.</summary>
public sealed class UpdateOfferTests
{
    private const long INSTALLED = 200;

    [Fact]
    public void AStableNewerReleaseWithOneApkIsOffered()
    {
        UpdateOffer? offer = UpdateOffers.Choose(UpdateFixtures.Release("v0.3.1"), INSTALLED);

        Assert.NotNull(offer);
        Assert.Equal("0.3.1", offer.Version.ToString());
        Assert.Equal(301, offer.VersionCode);
        Assert.Equal("kynex-0.3.1.apk", offer.Apk.Name);
    }

    [Theory]
    [InlineData("v0.2.0")]
    [InlineData("v0.1.9")]
    public void TheInstalledOrAnOlderVersionIsNotOffered(string tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        Assert.Null(UpdateOffers.Choose(UpdateFixtures.Release(tag), INSTALLED));
    }

    [Theory]
    [InlineData("0.3.0")]
    [InlineData("v0.3")]
    [InlineData("v0.3.0-beta.1")]
    [InlineData("v00.3.0")]
    [InlineData("v0.100.0")]
    [InlineData("v0.3.100")]
    [InlineData("")]
    public void ATagThatIsNotAStableReleaseVersionIsNotOffered(string tag)
    {
        ArgumentNullException.ThrowIfNull(tag);
        Assert.Null(UpdateOffers.Choose(UpdateFixtures.Release(tag, apkName: "kynex-0.3.0.apk"), INSTALLED));
    }

    [Fact]
    public void ADraftOrAPreReleaseIsNotOffered()
    {
        Assert.Null(UpdateOffers.Choose(UpdateFixtures.Release("v0.3.0") with { IsDraft = true }, INSTALLED));
        Assert.Null(UpdateOffers.Choose(UpdateFixtures.Release("v0.3.0") with { IsPrerelease = true }, INSTALLED));
    }

    [Fact]
    public void AReleaseWithoutExactlyOneMatchingApkIsNotOffered()
    {
        PublishedRelease release = UpdateFixtures.Release("v0.3.0");

        Assert.Null(UpdateOffers.Choose(release with { Assets = [] }, INSTALLED));
        Assert.Null(UpdateOffers.Choose(release with { Assets = [release.Assets[0], release.Assets[0]] }, INSTALLED));
        Assert.Null(UpdateOffers.Choose(UpdateFixtures.Release("v0.3.0", apkName: "kynex-0.2.9.apk"), INSTALLED));
        Assert.Null(UpdateOffers.Choose(UpdateFixtures.Release("v0.3.0", apkName: "kynex.apk"), INSTALLED));
    }

    [Fact]
    public void AnEmptyApkIsNotOffered()
    {
        PublishedRelease release = UpdateFixtures.Release("v0.3.0");

        Assert.Null(UpdateOffers.Choose(release with { Assets = [release.Assets[0] with { Size = 0 }] }, INSTALLED));
    }

    [Fact]
    public void OtherAssetsBesideTheApkDoNotMatter()
    {
        PublishedRelease release = UpdateFixtures.Release("v0.3.0");
        ReleaseAsset notes = new("notes.txt", new Uri("https://github.com/daniel-kindl/kynex/releases/download/v0.3.0/notes.txt"), 10, Sha256: null);

        Assert.NotNull(UpdateOffers.Choose(release with { Assets = [notes, release.Assets[0]] }, INSTALLED));
    }

    [Theory]
    [InlineData("1.2.3", 10203)]
    [InlineData("0.2.0", 200)]
    [InlineData("0.99.99", 9999)]
    public void TheVersionCodeFollowsTheReleaseWorkflow(string version, long code)
    {
        Assert.Equal(code, ReleaseVersion.Parse(version)!.VersionCode);
    }
}

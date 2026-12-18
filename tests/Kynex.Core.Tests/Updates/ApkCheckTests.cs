using Kynex.Core.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

/// <summary>R22: Kynex hands off only an APK of the installed app, at the offered version, with the installed signer.</summary>
public sealed class ApkCheckTests
{
    private static readonly InstalledApp Installed = new(UpdateFixtures.PACKAGE, VersionCode: 200, UpdateFixtures.SIGNER);
    private static readonly UpdateOffer Offer = UpdateOffers.Choose(UpdateFixtures.Release("v0.3.0"), installedVersionCode: 200)!;

    [Fact]
    public void TheMatchingApkPasses()
    {
        Assert.Equal(UpdateProblem.None, ApkCheck.Verify(UpdateFixtures.Facts(), Installed, Offer));
    }

    [Fact]
    public void AFileThatAndroidCannotReadIsRefused()
    {
        Assert.Equal(UpdateProblem.NotAnApk, ApkCheck.Verify(facts: null, Installed, Offer));
    }

    [Fact]
    public void AnotherPackageIsRefused()
    {
        Assert.Equal(UpdateProblem.WrongPackage, ApkCheck.Verify(UpdateFixtures.Facts() with { PackageName = "dev.example.other" }, Installed, Offer));
    }

    [Fact]
    public void AnotherVersionCodeIsRefused()
    {
        Assert.Equal(UpdateProblem.WrongVersion, ApkCheck.Verify(UpdateFixtures.Facts() with { VersionCode = 301 }, Installed, Offer));
    }

    [Fact]
    public void AnotherSignerIsRefused()
    {
        Assert.Equal(UpdateProblem.WrongSigner, ApkCheck.Verify(UpdateFixtures.Facts() with { Signers = [new string('b', 64)] }, Installed, Offer));
    }

    [Fact]
    public void NoSignerOrASecondSignerIsRefused()
    {
        Assert.Equal(UpdateProblem.WrongSigner, ApkCheck.Verify(UpdateFixtures.Facts() with { Signers = [] }, Installed, Offer));
        Assert.Equal(UpdateProblem.WrongSigner, ApkCheck.Verify(UpdateFixtures.Facts() with { Signers = [UpdateFixtures.SIGNER, new string('b', 64)] }, Installed, Offer));
    }

    [Fact]
    public void TheSignerComparisonIgnoresTheCase()
    {
        Assert.Equal(UpdateProblem.None, ApkCheck.Verify(UpdateFixtures.Facts() with { Signers = [UpdateFixtures.SIGNER.ToUpperInvariant()] }, Installed, Offer));
    }
}

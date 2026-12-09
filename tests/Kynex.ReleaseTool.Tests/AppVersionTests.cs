using System;
using Xunit;

namespace Kynex.ReleaseTool.Tests;

/// <summary>
/// The release version and the version code rule: the version code is major * 10000 + minor * 100 + patch, so a higher
/// version always has a higher version code.
/// </summary>
public sealed class AppVersionTests
{
    [Theory]
    [InlineData("0.1.0", 100)]
    [InlineData("0.1.1", 101)]
    [InlineData("0.2.0", 200)]
    [InlineData("1.0.0", 10000)]
    [InlineData("1.2.3", 10203)]
    [InlineData("209999.99.99", 2_099_999_999)]
    public void TheVersionCodeFollowsTheFormula(string version, long expected)
    {
        Assert.Equal(expected, AppVersion.Parse(version)!.VersionCode);
    }

    [Theory]
    [InlineData("0.1.99", "0.2.0")]
    [InlineData("0.99.99", "1.0.0")]
    [InlineData("1.2.3", "1.2.4")]
    [InlineData("1.2.3", "1.3.0")]
    [InlineData("1.2.3", "2.0.0")]
    public void AHigherVersionHasAHigherVersionCode(string lower, string higher)
    {
        Assert.True(AppVersion.Parse(higher)!.VersionCode > AppVersion.Parse(lower)!.VersionCode);
    }

    [Theory]
    [InlineData("1.2")]
    [InlineData("1.2.3.4")]
    [InlineData("v1.2.3")]
    [InlineData("01.2.3")]
    [InlineData("1.2.3-beta.1")]
    [InlineData("1.100.0")]
    [InlineData("1.2.100")]
    [InlineData("210000.0.0")]
    [InlineData("")]
    public void ParseRefusesTextThatIsNotAStrictVersionInsideTheFormula(string text)
    {
        Assert.Null(AppVersion.Parse(text));
    }

    [Fact]
    public void BumpResetsTheLowerParts()
    {
        AppVersion version = AppVersion.Parse("1.2.3")!;

        Assert.Equal("1.2.4", version.Bump(VersionBump.Patch)!.ToString());
        Assert.Equal("1.3.0", version.Bump(VersionBump.Minor)!.ToString());
        Assert.Equal("2.0.0", version.Bump(VersionBump.Major)!.ToString());
    }

    [Theory]
    [InlineData("0.1.99", nameof(VersionBump.Patch))]
    [InlineData("0.99.1", nameof(VersionBump.Minor))]
    [InlineData("209999.0.0", nameof(VersionBump.Major))]
    public void ABumpPastTheFormulaLimitsGivesNoVersion(string version, string bump)
    {
        Assert.Null(AppVersion.Parse(version)!.Bump(Enum.Parse<VersionBump>(bump)));
    }

    [Fact]
    public void ReleaseTagsReadOnlyStrictVPrefixedVersions()
    {
        Assert.Equal(
            ["0.1.0", "0.2.0"],
            [.. AppVersion.ReleaseTags(["v0.1.0", "release-1.0.0", "v1.2", "v1.2.3-beta", "0.3.0", "v0.2.0"]).ConvertAll(static version => version.ToString())]);
    }
}

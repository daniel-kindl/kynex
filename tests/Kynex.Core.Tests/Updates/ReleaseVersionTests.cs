using Kynex.Core.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

public sealed class ReleaseVersionTests
{
    [Theory]
    [InlineData("0.0.0", 0, 0, 0)]
    [InlineData("1.2.3", 1, 2, 3)]
    [InlineData("10.20.300", 10, 20, 300)]
    [InlineData("999999999.0.1", 999_999_999, 0, 1)]
    public void ReadsAStableVersion(string text, int major, int minor, int patch)
    {
        ReleaseVersion? version = ReleaseVersion.Parse(text);

        Assert.NotNull(version);
        Assert.Equal(major, version.Major);
        Assert.Equal(minor, version.Minor);
        Assert.Equal(patch, version.Patch);
        Assert.Equal(text, version.ToString());
    }

    [Theory]
    [InlineData("")]
    [InlineData("1")]
    [InlineData("1.2")]
    [InlineData("1.2.3.4")]
    [InlineData("01.2.3")]
    [InlineData("1.02.3")]
    [InlineData("1.2.03")]
    [InlineData("v1.2.3")]
    [InlineData("1.2.3-beta.1")]
    [InlineData("1.2.3+build.5")]
    [InlineData("1.2.-3")]
    [InlineData("+1.2.3")]
    [InlineData(" 1.2.3")]
    [InlineData("1.2.3 ")]
    [InlineData("1..3")]
    [InlineData("1.2.x")]
    [InlineData("1000000000.0.0")]
    [InlineData("1.2.٣")]
    public void RejectsAVersionThatIsNotStrictStableSemVer(string text)
    {
        Assert.Null(ReleaseVersion.Parse(text));
    }

    [Theory]
    [InlineData("1.0.0", "1.0.1")]
    [InlineData("1.0.9", "1.1.0")]
    [InlineData("1.9.0", "1.10.0")]
    [InlineData("1.99.99", "2.0.0")]
    public void OrdersByNumberAndNotByText(string lower, string higher)
    {
        ReleaseVersion low = ReleaseVersion.Parse(lower)!;
        ReleaseVersion high = ReleaseVersion.Parse(higher)!;

        Assert.True(low < high);
        Assert.True(high > low);
        Assert.True(low.CompareTo(high) < 0);
        Assert.NotEqual(low, high);
    }

    [Fact]
    public void EqualVersionsAreEqual()
    {
        Assert.Equal(ReleaseVersion.Parse("1.2.3"), ReleaseVersion.Parse("1.2.3"));
        Assert.True(ReleaseVersion.Parse("1.2.3")! >= ReleaseVersion.Parse("1.2.3")!);
        Assert.True(ReleaseVersion.Parse("1.2.3")! <= ReleaseVersion.Parse("1.2.3")!);
    }
}

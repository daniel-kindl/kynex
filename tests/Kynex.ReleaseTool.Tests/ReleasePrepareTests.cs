using System;
using System.Collections.Generic;
using Xunit;

namespace Kynex.ReleaseTool.Tests;

/// <summary>
/// The prepare command of the one-button release: it selects the next version from the conventional commit titles since
/// the latest release tag, writes the version and the version code to the Android project, and moves the Unreleased
/// entries of the changelog under the new version. It refuses a release when nothing is releasable.
/// </summary>
public sealed class ReleasePrepareTests
{
    private const string CSPROJ = "<Project Sdk=\"Microsoft.NET.Sdk\">\n  <PropertyGroup>\n    <ApplicationId>dev.danielkindl.kynex</ApplicationId>\n    <ApplicationVersion>1</ApplicationVersion>\n    <ApplicationDisplayVersion>0.1.0</ApplicationDisplayVersion>\n    <!-- keep this comment -->\n  </PropertyGroup>\n</Project>\n";
    private const string CHANGELOG = "# Changelog\n\n## Unreleased\n\n- Add routines.\n- Add the weekly schedule.\n";
    private const string RELEASED_CHANGELOG = "# Changelog\n\n## Unreleased\n\n- Fix the rest timer.\n\n## 0.2.0\n\n- Add routines.\n";

    private static readonly ReleaseCommit Fix = new("fix(ui): keep the focus on Progress choices (#108)", string.Empty);
    private static readonly ReleaseCommit Perf = new("perf(progress): build sections on the screen (#109)", string.Empty);
    private static readonly ReleaseCommit Docs = new("docs(evidence): record owner decisions (#113)", string.Empty);
    private static readonly ReleaseCommit Feature = new("feat(schedule): add the weekly schedule (#90)", string.Empty);

    [Fact]
    public void AutoRaisesThePatchForAFixAPerfOrAnotherTitle()
    {
        Assert.Equal("0.1.1", Next("0.1.0", [Fix]));
        Assert.Equal("0.1.1", Next("0.1.0", [Perf]));
        Assert.Equal("0.1.1", Next("0.1.0", [Docs, new ReleaseCommit("Bump Avalonia from 12.1.5 to 12.1.6", string.Empty)]));
    }

    [Fact]
    public void AutoRaisesTheMinorForAFeature()
    {
        Assert.Equal("1.3.0", Next("1.2.3", [Fix, Feature, Docs]));
    }

    [Fact]
    public void AutoRaisesTheMajorForABreakingChange()
    {
        Assert.Equal("2.0.0", Next("1.2.3", [new ReleaseCommit("fix!: drop the old store path", string.Empty)]));
        Assert.Equal("2.0.0", Next("1.2.3", [new ReleaseCommit("refactor(store): new layout", "Some text.\n\nBREAKING CHANGE: the old layout is gone.")]));
        Assert.Equal("2.0.0", Next("1.2.3", [new ReleaseCommit("feat(store)!: new layout", string.Empty), Feature]));
    }

    [Fact]
    public void AutoRaisesOnlyTheMinorForABreakingChangeWhileTheMajorIsZero()
    {
        Assert.Equal("0.2.0", Next("0.1.0", [new ReleaseCommit("feat(store)!: new layout", string.Empty)]));
    }

    [Fact]
    public void AnExplicitBumpOverridesTheCommits()
    {
        Assert.Equal("0.1.1", Next("0.1.0", [Feature], VersionBump.Patch));
        Assert.Equal("0.2.0", Next("0.1.0", [Docs], VersionBump.Minor));
        Assert.Equal("1.0.0", Next("0.1.0", [Docs], VersionBump.Major));
    }

    [Fact]
    public void WithNoTagTheReleaseStartsFromTheProjectVersion()
    {
        PreparePlan plan = ReleasePrepare.Run(Request(CSPROJ, CHANGELOG, [], [Fix, Feature]));

        Assert.Equal(ReleaseProblem.None, plan.Problem);
        Assert.Equal("0.2.0", plan.Release!.Version.ToString());
        Assert.Null(plan.Release.PreviousTag);
    }

    [Fact]
    public void WithATagTheReleaseStartsFromTheHighestTag()
    {
        string csproj = CSPROJ.Replace(">1<", ">200<", StringComparison.Ordinal).Replace("0.1.0", "0.2.0", StringComparison.Ordinal);

        PreparePlan plan = ReleasePrepare.Run(Request(csproj, RELEASED_CHANGELOG, ["v0.1.0", "v0.2.0", "nightly"], [Fix]));

        Assert.Equal(ReleaseProblem.None, plan.Problem);
        Assert.Equal("0.2.1", plan.Release!.Version.ToString());
        Assert.Equal("v0.2.0", plan.Release.PreviousTag);
    }

    [Fact]
    public void ThePreparedProjectHasTheNewVersionAndTheFormulaVersionCode()
    {
        PreparePlan plan = ReleasePrepare.Run(Request(CSPROJ, CHANGELOG, [], [Fix]));

        Assert.Equal(101, plan.Release!.VersionCode);
        Assert.Equal(
            CSPROJ.Replace("<ApplicationVersion>1<", "<ApplicationVersion>101<", StringComparison.Ordinal)
                .Replace("<ApplicationDisplayVersion>0.1.0<", "<ApplicationDisplayVersion>0.1.1<", StringComparison.Ordinal),
            plan.Release.Csproj);
        Assert.Equal(new AndroidVersion("0.1.1", 101), AndroidVersionSource.Read(plan.Release.Csproj));
    }

    [Fact]
    public void AVersionCodeThatIsNotHigherThanTheProjectIsRefused()
    {
        string csproj = CSPROJ.Replace("<ApplicationVersion>1<", "<ApplicationVersion>5000<", StringComparison.Ordinal);

        PreparePlan plan = ReleasePrepare.Run(Request(csproj, CHANGELOG, [], [Fix]));

        Assert.Equal(ReleaseProblem.VersionCodeNotHigher, plan.Problem);
        Assert.Null(plan.Release);
    }

    [Fact]
    public void TheUnreleasedEntriesMoveUnderTheNewVersion()
    {
        PreparePlan plan = ReleasePrepare.Run(Request(CSPROJ, CHANGELOG, [], [Feature]));

        Assert.Equal("# Changelog\n\n## Unreleased\n\n## 0.2.0\n\n- Add routines.\n- Add the weekly schedule.\n", plan.Release!.Changelog);
    }

    [Fact]
    public void TheNewSectionGoesAboveTheEarlierReleases()
    {
        string csproj = CSPROJ.Replace(">1<", ">200<", StringComparison.Ordinal).Replace("0.1.0", "0.2.0", StringComparison.Ordinal);

        PreparePlan plan = ReleasePrepare.Run(Request(csproj, RELEASED_CHANGELOG, ["v0.2.0"], [Fix]));

        Assert.Equal("# Changelog\n\n## Unreleased\n\n## 0.2.1\n\n- Fix the rest timer.\n\n## 0.2.0\n\n- Add routines.\n", plan.Release!.Changelog);
    }

    [Fact]
    public void TheNotesAreTheUnreleasedEntries()
    {
        PreparePlan plan = ReleasePrepare.Run(Request(CSPROJ, CHANGELOG.Replace("\n", "\r\n", StringComparison.Ordinal), [], [Feature]));

        Assert.Equal("- Add routines.\n- Add the weekly schedule.", plan.Release!.Notes);
        Assert.Equal(plan.Release.Notes, ChangelogUpdate.ForVersion(plan.Release.Changelog, plan.Release.Version));
    }

    [Fact]
    public void NoCommitSinceTheTagIsRefused()
    {
        Assert.Equal(ReleaseProblem.NothingToRelease, ReleasePrepare.Run(Request(CSPROJ, CHANGELOG, ["v0.1.0"], [])).Problem);
    }

    [Fact]
    public void AnEmptyUnreleasedSectionIsRefused()
    {
        Assert.Equal(ReleaseProblem.NoUnreleasedNotes, ReleasePrepare.Run(Request(CSPROJ, "# Changelog\n\n## Unreleased\n\n## 0.1.0\n\n- First.\n", [], [Fix])).Problem);
    }

    [Fact]
    public void AChangelogWithNoUnreleasedHeadingIsRefused()
    {
        Assert.Equal(ReleaseProblem.ChangelogInvalid, ReleasePrepare.Run(Request(CSPROJ, "# Changelog\n\n- Add routines.\n", [], [Fix])).Problem);
    }

    [Fact]
    public void AnExistingTagIsRefused()
    {
        PreparePlan plan = ReleasePrepare.Run(Request(CSPROJ, CHANGELOG, [], [Fix], allTags: ["v0.1.1"]));

        Assert.Equal(ReleaseProblem.TagExists, plan.Problem);
    }

    [Theory]
    [InlineData("<Project><PropertyGroup><ApplicationDisplayVersion>0.1.0</ApplicationDisplayVersion></PropertyGroup></Project>")]
    [InlineData("<Project><PropertyGroup><ApplicationVersion>1</ApplicationVersion></PropertyGroup></Project>")]
    [InlineData("<Project><PropertyGroup><ApplicationVersion>1</ApplicationVersion><ApplicationVersion>2</ApplicationVersion><ApplicationDisplayVersion>0.1.0</ApplicationDisplayVersion></PropertyGroup></Project>")]
    [InlineData("<Project><PropertyGroup><ApplicationVersion>one</ApplicationVersion><ApplicationDisplayVersion>0.1.0</ApplicationDisplayVersion></PropertyGroup></Project>")]
    [InlineData("<Project><PropertyGroup><ApplicationVersion>1</ApplicationVersion><ApplicationDisplayVersion>0.1</ApplicationDisplayVersion></PropertyGroup></Project>")]
    public void AProjectWithNoClearVersionIsRefused(string csproj)
    {
        Assert.Equal(ReleaseProblem.VersionSourceInvalid, ReleasePrepare.Run(Request(csproj, CHANGELOG, [], [Fix])).Problem);
    }

    [Fact]
    public void ABumpPastTheFormulaLimitsIsRefused()
    {
        string csproj = CSPROJ.Replace("0.1.0", "0.1.99", StringComparison.Ordinal);

        Assert.Equal(ReleaseProblem.InvalidVersion, ReleasePrepare.Run(Request(csproj, CHANGELOG, [], [Fix])).Problem);
    }

    [Theory]
    [InlineData("auto", nameof(VersionBump.Auto))]
    [InlineData("patch", nameof(VersionBump.Patch))]
    [InlineData("minor", nameof(VersionBump.Minor))]
    [InlineData("major", nameof(VersionBump.Major))]
    public void TheBumpInputMapsToABump(string text, string expected)
    {
        Assert.Equal(Enum.Parse<VersionBump>(expected), ReleasePrepare.ParseBump(text));
    }

    [Fact]
    public void AnUnknownBumpInputIsRefused()
    {
        _ = Assert.Throws<ArgumentException>(static () => ReleasePrepare.ParseBump("huge"));
    }

    private static string Next(string current, IReadOnlyList<ReleaseCommit> commits, VersionBump bump = VersionBump.Auto)
    {
        return ReleasePrepare.NextVersion(AppVersion.Parse(current)!, commits, bump)!.ToString();
    }

    private static PrepareRequest Request(string csproj, string changelog, IReadOnlyList<string> mergedTags, IReadOnlyList<ReleaseCommit> commits, IReadOnlyList<string>? allTags = null)
    {
        return new PrepareRequest(csproj, changelog, mergedTags, allTags ?? mergedTags, commits, VersionBump.Auto);
    }
}

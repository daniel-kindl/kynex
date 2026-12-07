using System;
using Kynex.Infrastructure.Tests.Updates;
using Kynex.Infrastructure.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.ReleaseTool.Tests;

/// <summary>Version monotonicity: a new release must have a higher version and version code than the last release.</summary>
public sealed class NextReleaseTests
{
    private readonly Ed25519TestSigner _signer = new();

    [Fact]
    public void TheFirstReleaseGetsSequenceOne()
    {
        NextPlan plan = NextRelease.Plan("1.0.0", 1, previous: null, _signer.Trust, new Ed25519MetadataVerifier());

        Assert.Equal(ReleaseProblem.None, plan.Problem);
        Assert.Equal(1, plan.Sequence);
    }

    [Fact]
    public void AHigherReleaseGetsTheNextSequence()
    {
        NextPlan plan = NextRelease.Plan("1.3.0", 13, Previous("1.2.0", 12, 4), _signer.Trust, new Ed25519MetadataVerifier());

        Assert.Equal(ReleaseProblem.None, plan.Problem);
        Assert.Equal(5, plan.Sequence);
    }

    [Theory]
    [InlineData("1.2.0", 13, nameof(ReleaseProblem.VersionNotHigher))]
    [InlineData("1.1.9", 13, nameof(ReleaseProblem.VersionNotHigher))]
    [InlineData("1.3.0", 12, nameof(ReleaseProblem.VersionCodeNotHigher))]
    [InlineData("1.3.0", 11, nameof(ReleaseProblem.VersionCodeNotHigher))]
    [InlineData("1.3", 13, nameof(ReleaseProblem.InvalidVersion))]
    [InlineData("1.3.0-beta.1", 13, nameof(ReleaseProblem.InvalidVersion))]
    [InlineData("1.3.0", 0, nameof(ReleaseProblem.InvalidVersion))]
    public void ARefusedReleaseNamesTheProblem(string version, long versionCode, string expected)
    {
        NextPlan plan = NextRelease.Plan(version, versionCode, Previous("1.2.0", 12, 4), _signer.Trust, new Ed25519MetadataVerifier());

        Assert.Equal(Enum.Parse<ReleaseProblem>(expected), plan.Problem);
    }

    [Fact]
    public void APreviousManifestThatDoesNotVerifyStopsTheRelease()
    {
        PreviousRelease previous = Previous("1.2.0", 12, 4);
        PreviousRelease other = new(previous.Manifest, new Ed25519TestSigner().Sign(previous.Manifest));

        NextPlan plan = NextRelease.Plan("1.3.0", 13, other, _signer.Trust, new Ed25519MetadataVerifier());

        Assert.Equal(ReleaseProblem.PreviousManifestInvalid, plan.Problem);
    }

    private PreviousRelease Previous(string version, int versionCode, long sequence)
    {
        byte[] manifest = MetadataFixtures.Manifest(new ManifestFields(version, versionCode, sequence));
        return new PreviousRelease(manifest, _signer.Sign(manifest));
    }
}

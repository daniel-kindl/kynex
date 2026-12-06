using System;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

public sealed class UpdateTrustTests
{
    [Fact]
    public void TheProductionTrustHasTheCanonicalRepositoryAndNoPinnedKeyYet()
    {
        UpdateTrust production = UpdateTrust.Production;

        Assert.Equal("daniel-kindl/kynex", production.Repository);
        Assert.Equal("dev.danielkindl.kynex", production.ApplicationId);
        Assert.False(production.IsConfigured);
    }

    [Fact]
    public void ATrustWithAKeyAndACertificateIsConfigured()
    {
        Assert.True(new FakeMetadataSigner().Trust.IsConfigured);
        Assert.Equal(TimeSpan.FromDays(30), new FakeMetadataSigner().Trust.RevocationFreshness);
    }

    [Theory]
    [InlineData(31)]
    [InlineData(33)]
    public void RejectsAKeyThatIsNotThirtyTwoBytes(int length)
    {
        _ = Assert.Throws<ArgumentException>(() => new UpdateTrust(MetadataFixtures.Repository, MetadataFixtures.ApplicationId, new byte[length], MetadataFixtures.CertificateSha256));
    }

    [Theory]
    [InlineData("kynex")]
    [InlineData("a/b/c")]
    [InlineData("/kynex")]
    public void RejectsARepositoryThatIsNotOwnerAndName(string repository)
    {
        _ = Assert.Throws<ArgumentException>(() => new UpdateTrust(repository, MetadataFixtures.ApplicationId, new byte[32], MetadataFixtures.CertificateSha256));
    }

    [Fact]
    public void RejectsACertificateFingerprintThatIsNotLowercaseHex()
    {
        _ = Assert.Throws<ArgumentException>(() => new UpdateTrust(MetadataFixtures.Repository, MetadataFixtures.ApplicationId, new byte[32], new string('C', 64)));
    }

    [Fact]
    public void CopiesTheKey()
    {
        byte[] key = new byte[32];
        UpdateTrust trust = new(MetadataFixtures.Repository, MetadataFixtures.ApplicationId, key, MetadataFixtures.CertificateSha256);
        key[0] = 9;

        Assert.Equal(0, trust.MetadataPublicKey.Span[0]);
    }
}

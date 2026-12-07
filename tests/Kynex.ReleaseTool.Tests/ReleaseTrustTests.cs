using System;
using Kynex.Core.Updates;
using Xunit;

namespace Kynex.ReleaseTool.Tests;

/// <summary>AC-052: the tool uses the production pins, unless a dry run gives both test pins.</summary>
public sealed class ReleaseTrustTests
{
    [Fact]
    public void WithNoOptionsTheToolUsesTheProductionPins()
    {
        Assert.Same(UpdateTrust.Production, ReleaseTrust.From(publicKey: null, certificate: null));
    }

    [Fact]
    public void ADryRunGivesBothTestPins()
    {
        byte[] key = new byte[32];
        key[0] = 7;
        string certificate = new('e', 64);

        UpdateTrust trust = ReleaseTrust.From(Convert.ToBase64String(key), certificate);

        Assert.Equal(UpdateTrust.Production.Repository, trust.Repository);
        Assert.Equal(UpdateTrust.Production.ApplicationId, trust.ApplicationId);
        Assert.Equal(key, trust.MetadataPublicKey.ToArray());
        Assert.Equal(certificate, trust.SigningCertificateSha256);
        Assert.True(trust.IsConfigured);
    }

    [Theory]
    [InlineData("AAAA", null)]
    [InlineData(null, "eeee")]
    public void OnlyOneTestPinIsRefused(string? publicKey, string? certificate)
    {
        _ = Assert.Throws<ArgumentException>(() => ReleaseTrust.From(publicKey, certificate));
    }
}

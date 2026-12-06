using System;
using System.Text;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

public sealed class RevocationLedgerTests
{
    private static readonly DateTimeOffset IssuedAt = new(2026, 12, 1, 8, 0, 0, TimeSpan.Zero);
    private readonly FakeMetadataSigner _signer = new();

    [Fact]
    public void ReadsASignedLedger()
    {
        string hash = MetadataFixtures.ApkSha256("1.1.0");
        byte[] ledger = MetadataFixtures.Ledger(new LedgerFields(4, IssuedAt) { Versions = ["1.0.0", "1.1.0"], ApkSha256 = [hash] });

        MetadataResult<RevocationLedger> result = RevocationLedger.Read(MetadataFixtures.Envelope(ledger, _signer.Sign(ledger)), _signer.Trust, _signer);

        Assert.Null(result.Rejection);
        RevocationLedger read = result.Value!;
        Assert.Equal(4, read.Sequence);
        Assert.Equal(IssuedAt, read.IssuedAt);
        Assert.Equal([ReleaseVersion.Parse("1.0.0")!, ReleaseVersion.Parse("1.1.0")!], read.RevokedVersions);
        Assert.Equal([hash], read.RevokedApkSha256);
        Assert.Equal(Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(ledger)), read.Digest);
    }

    [Fact]
    public void RevokesByVersionOrByApkHash()
    {
        string hash = MetadataFixtures.ApkSha256("1.3.0");
        RevocationLedger ledger = RevocationLedger.Read(_signer.SignedEnvelope(new LedgerFields(1, IssuedAt) { Versions = ["1.1.0"], ApkSha256 = [hash] }), _signer.Trust, _signer).Value!;

        Assert.True(ledger.IsRevoked(ReleaseVersion.Parse("1.1.0")!, apkSha256: null));
        Assert.True(ledger.IsRevoked(ReleaseVersion.Parse("1.3.0")!, hash));
        Assert.False(ledger.IsRevoked(ReleaseVersion.Parse("1.3.0")!, apkSha256: null));
        Assert.False(ledger.IsRevoked(ReleaseVersion.Parse("1.2.0")!, MetadataFixtures.ApkSha256("1.2.0")));
    }

    [Fact]
    public void RejectsALedgerWithAChangedByte()
    {
        byte[] ledger = MetadataFixtures.Ledger(new LedgerFields(4, IssuedAt) { Versions = ["1.1.0"] });
        byte[] signature = _signer.Sign(ledger);
        byte[] changed = Encoding.ASCII.GetBytes(Encoding.ASCII.GetString(ledger).Replace("1.1.0", "1.1.1", StringComparison.Ordinal));

        Assert.Equal(ReleaseRejection.InvalidSignature, RevocationLedger.Read(MetadataFixtures.Envelope(changed, signature), _signer.Trust, _signer).Rejection);
    }

    [Fact]
    public void RejectsALedgerOfAnotherKey()
    {
        FakeMetadataSigner other = new(seed: 3);

        Assert.Equal(ReleaseRejection.InvalidSignature, RevocationLedger.Read(other.SignedEnvelope(new LedgerFields(4, IssuedAt)), _signer.Trust, _signer).Rejection);
    }

    [Theory]
    [InlineData(/*lang=json*/ "{'ledger':'e30='}")]
    [InlineData(/*lang=json*/ "{'signature':'e30='}")]
    [InlineData(/*lang=json*/ "{'ledger':'e30=','signature':1}")]
    [InlineData(/*lang=json*/ "{'extra':1,'ledger':'e30=','signature':'e30='}")]
    [InlineData(/*lang=json*/ "{'ledger':'e30','signature':'e30='}")]
    [InlineData(/*lang=json*/ "{'ledger':'e30=','signature':'e3 0='}")]
    [InlineData(/*lang=json*/ "{'ledger':'e30=','signature':''}")]
    public void RejectsAMalformedEnvelope(string json)
    {
        Assert.Equal(ReleaseRejection.Malformed, RevocationLedger.Read(TestJson.Bytes(json), _signer.Trust, _signer).Rejection);
    }

    [Fact]
    public void RejectsAnEnvelopeThatIsNotCanonical()
    {
        byte[] envelope = _signer.SignedEnvelope(new LedgerFields(4, IssuedAt));
        byte[] spaced = Encoding.ASCII.GetBytes(Encoding.ASCII.GetString(envelope).Replace(",", ", ", StringComparison.Ordinal));

        Assert.Equal(ReleaseRejection.NotCanonical, RevocationLedger.Read(spaced, _signer.Trust, _signer).Rejection);
    }

    [Fact]
    public void RejectsASignedLedgerThatIsNotCanonical()
    {
        byte[] ledger = Encoding.ASCII.GetBytes(Encoding.ASCII.GetString(MetadataFixtures.Ledger(new LedgerFields(4, IssuedAt))) + " ");

        Assert.Equal(ReleaseRejection.NotCanonical, RevocationLedger.Read(MetadataFixtures.Envelope(ledger, _signer.Sign(ledger)), _signer.Trust, _signer).Rejection);
    }

    [Fact]
    public void RejectsAnOversizedEnvelope()
    {
        byte[] envelope = new byte[RevocationLedger.MaxBytes + 1];

        Assert.Equal(ReleaseRejection.Oversized, RevocationLedger.Read(envelope, _signer.Trust, _signer).Rejection);
    }

    [Fact]
    public void RejectsAnUnknownSchemaVersion()
    {
        Assert.Equal(ReleaseRejection.UnknownSchema, RevocationLedger.Read(_signer.SignedEnvelope(new LedgerFields(4, IssuedAt) { SchemaVersion = 2 }), _signer.Trust, _signer).Rejection);
    }

    [Fact]
    public void RejectsAForeignRepository()
    {
        Assert.Equal(ReleaseRejection.ForeignRepository, RevocationLedger.Read(_signer.SignedEnvelope(new LedgerFields(4, IssuedAt) { Repository = "someone/kynex" }), _signer.Trust, _signer).Rejection);
    }

    [Theory]
    [InlineData("sequence zero")]
    [InlineData("issued at zero")]
    [InlineData("short version")]
    [InlineData("duplicate version")]
    [InlineData("bad hash")]
    [InlineData("duplicate hash")]
    public void RejectsAMalformedLedger(string fault)
    {
        LedgerFields fields = fault switch
        {
            "sequence zero" => new LedgerFields(0, IssuedAt),
            "issued at zero" => new LedgerFields(4, DateTimeOffset.FromUnixTimeSeconds(0)),
            "short version" => new LedgerFields(4, IssuedAt) { Versions = ["1.1"] },
            "duplicate version" => new LedgerFields(4, IssuedAt) { Versions = ["1.1.0", "1.1.0"] },
            "bad hash" => new LedgerFields(4, IssuedAt) { ApkSha256 = ["xyz"] },
            _ => new LedgerFields(4, IssuedAt) { ApkSha256 = [new string('a', 64), new string('a', 64)] },
        };

        Assert.Equal(ReleaseRejection.Malformed, RevocationLedger.Read(_signer.SignedEnvelope(fields), _signer.Trust, _signer).Rejection);
    }

    [Fact]
    public void RejectsALedgerWithMissingFields()
    {
        byte[] ledger = TestJson.Bytes(/*lang=json*/ "{'schemaVersion':1}");

        Assert.Equal(ReleaseRejection.Malformed, RevocationLedger.Read(MetadataFixtures.Envelope(ledger, _signer.Sign(ledger)), _signer.Trust, _signer).Rejection);
    }
}

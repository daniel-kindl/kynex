using System;
using System.Numerics;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Infrastructure.Tests.Updates;

public sealed class Ed25519MetadataVerifierTests
{
    private readonly Ed25519MetadataVerifier _verifier = new();

    [Theory]
    [InlineData(
        "d75a980182b10ab7d54bfed3c964073a0ee172f3daa62325af021a68f707511a",
        "",
        "e5564300c360ac729086e2cc806e828a84877f1eb8e5d974d873e065224901555fb8821590a33bacc61e39701cf9b46bd25bf5f0595bbe24655141438e7a100b")]
    [InlineData(
        "3d4017c3e843895a92b70aa74d1b7ebc9c982ccf2ec4968cc0cd55f12af4660c",
        "72",
        "92a009a9f0d4cab8720e820b5f642540a2b27b5416503f8fb3762223ebdb69da085ac1e43e15996e458f3613d0f11d8c387b2eaeb4302aeeb00d291612bb0c00")]
    [InlineData(
        "fc51cd8e6218a1a38da47ed00230f0580816ed13ba3303ac5deb911548908025",
        "af82",
        "6291d657deec24024827e69c3abe01a30ce548a284743a445e3680d7db5ac3ac18ff9b538d16f290ae67f760984dc6594a7c15e9716ed28dc027beceea1ec40a")]
    public void AcceptsTheRfc8032TestVectors(string publicKey, string message, string signature)
    {
        Assert.True(_verifier.Verify(Convert.FromHexString(publicKey), Convert.FromHexString(message), Convert.FromHexString(signature)));
    }

    [Fact]
    public void RejectsAChangedMessage()
    {
        (byte[] key, byte[] message, byte[] signature) = Vector3();
        message[1] ^= 0x01;

        Assert.False(_verifier.Verify(key, message, signature));
    }

    [Fact]
    public void RejectsAChangedSignature()
    {
        (byte[] key, byte[] message, byte[] signature) = Vector3();
        signature[63] ^= 0x01;

        Assert.False(_verifier.Verify(key, message, signature));
    }

    [Fact]
    public void RejectsTheSignatureWithAnotherKey()
    {
        (_, byte[] message, byte[] signature) = Vector3();
        byte[] otherKey = Convert.FromHexString("d75a980182b10ab7d54bfed3c964073a0ee172f3daa62325af021a68f707511a");

        Assert.False(_verifier.Verify(otherKey, message, signature));
    }

    [Theory]
    [InlineData(31, 64)]
    [InlineData(33, 64)]
    [InlineData(32, 63)]
    [InlineData(32, 65)]
    [InlineData(0, 0)]
    public void RejectsAKeyOrSignatureOfTheWrongLength(int keyLength, int signatureLength)
    {
        (byte[] key, byte[] message, byte[] signature) = Vector3();
        byte[] shortKey = new byte[keyLength];
        byte[] shortSignature = new byte[signatureLength];
        key.AsSpan(0, Math.Min(keyLength, key.Length)).CopyTo(shortKey);
        signature.AsSpan(0, Math.Min(signatureLength, signature.Length)).CopyTo(shortSignature);

        Assert.False(_verifier.Verify(shortKey, message, shortSignature));
    }

    [Fact]
    public void RejectsASignatureWithANonCanonicalScalar()
    {
        // S + L is the same scalar modulo L. A strict verifier must refuse it (RFC 8032 section 5.1.7), or a signature
        // has a second valid encoding.
        (byte[] key, byte[] message, byte[] signature) = Vector3();
        BigInteger order = BigInteger.Pow(2, 252) + BigInteger.Parse("27742317777372353535851937790883648493", System.Globalization.CultureInfo.InvariantCulture);
        BigInteger scalar = new(signature.AsSpan(32), isUnsigned: true, isBigEndian: false);
        byte[] changed = (scalar + order).ToByteArray(isUnsigned: true, isBigEndian: false);
        Assert.True(changed.Length <= 32);
        changed.CopyTo(signature, 32);

        Assert.False(_verifier.Verify(key, message, signature));
    }

    [Fact]
    public void VerifiesAManifestThatATestKeySigned()
    {
        Ed25519TestSigner signer = new();
        byte[] manifest = MetadataFixtures.Manifest(new ManifestFields("1.2.0", 12, 7));

        MetadataResult<UpdateManifest> trusted = UpdateManifest.Read(manifest, signer.Sign(manifest), signer.Trust, _verifier);
        MetadataResult<UpdateManifest> foreign = UpdateManifest.Read(manifest, new Ed25519TestSigner().Sign(manifest), signer.Trust, _verifier);

        Assert.Null(trusted.Rejection);
        Assert.Equal(ReleaseRejection.InvalidSignature, foreign.Rejection);
    }

    [Fact]
    public void VerifiesALedgerThatATestKeySigned()
    {
        Ed25519TestSigner signer = new();
        byte[] envelope = signer.SignedEnvelope(new LedgerFields(3, new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)) { Versions = ["1.0.0"] });

        MetadataResult<RevocationLedger> trusted = RevocationLedger.Read(envelope, signer.Trust, _verifier);
        MetadataResult<RevocationLedger> foreign = RevocationLedger.Read(envelope, new Ed25519TestSigner().Trust, _verifier);

        Assert.Equal(3, trusted.Value!.Sequence);
        Assert.Equal(ReleaseRejection.InvalidSignature, foreign.Rejection);
    }

    private static (byte[] Key, byte[] Message, byte[] Signature) Vector3()
    {
        return (
            Convert.FromHexString("fc51cd8e6218a1a38da47ed00230f0580816ed13ba3303ac5deb911548908025"),
            Convert.FromHexString("af82"),
            Convert.FromHexString("6291d657deec24024827e69c3abe01a30ce548a284743a445e3680d7db5ac3ac18ff9b538d16f290ae67f760984dc6594a7c15e9716ed28dc027beceea1ec40a"));
    }
}

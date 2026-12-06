using System;
using System.Security.Cryptography;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;

namespace Kynex.Core.Tests.Updates;

/// <summary>
/// A stand-in for Ed25519 in the core tests. A signature is the SHA-512 of the public key and the message. It proves
/// nothing about a signer. The infrastructure tests use real Ed25519 keys.
/// </summary>
internal sealed class FakeMetadataSigner : IMetadataSignatureVerifier
{
    public FakeMetadataSigner(byte seed = 1)
    {
        byte[] key = new byte[32];
        key.AsSpan().Fill(seed);
        PublicKey = key;
    }

    public byte[] PublicKey { get; }

    public UpdateTrust Trust => new(MetadataFixtures.Repository, MetadataFixtures.ApplicationId, PublicKey, MetadataFixtures.CertificateSha256);

    public static byte[] Sign(ReadOnlySpan<byte> publicKey, ReadOnlySpan<byte> message)
    {
        byte[] data = new byte[publicKey.Length + message.Length];
        publicKey.CopyTo(data);
        message.CopyTo(data.AsSpan(publicKey.Length));
        return SHA512.HashData(data);
    }

    public byte[] Sign(ReadOnlySpan<byte> message)
    {
        return Sign(PublicKey, message);
    }

    public byte[] SignedEnvelope(LedgerFields fields)
    {
        byte[] ledger = MetadataFixtures.Ledger(fields);
        return MetadataFixtures.Envelope(ledger, Sign(ledger));
    }

    public bool Verify(ReadOnlySpan<byte> publicKey, ReadOnlySpan<byte> message, ReadOnlySpan<byte> signature)
    {
        return signature.Length == 64 && Sign(publicKey, message).AsSpan().SequenceEqual(signature);
    }
}

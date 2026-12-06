using System;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Org.BouncyCastle.Crypto.Parameters;
using Org.BouncyCastle.Math.EC.Rfc8032;
using Org.BouncyCastle.Security;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>
/// A real Ed25519 signer for test fixtures. Each instance makes a new key pair at run time, so no private key is in the
/// repository. It is never a production key.
/// </summary>
internal sealed class Ed25519TestSigner
{
    private readonly Ed25519PrivateKeyParameters _privateKey = new(new SecureRandom());

    /// <summary>Gets the 32-byte public key.</summary>
    public byte[] PublicKey => _privateKey.GeneratePublicKey().GetEncoded();

    /// <summary>Gets a trust anchor that pins this test key and the fixture certificate.</summary>
    public UpdateTrust Trust => new(MetadataFixtures.Repository, MetadataFixtures.ApplicationId, PublicKey, MetadataFixtures.CertificateSha256);

    /// <summary>Signs a message.</summary>
    /// <param name="message">The message.</param>
    /// <returns>The 64-byte signature.</returns>
    public byte[] Sign(ReadOnlySpan<byte> message)
    {
        byte[] signature = new byte[Ed25519PrivateKeyParameters.SignatureSize];
        _privateKey.Sign(Ed25519.Algorithm.Ed25519, ctx: null, message.ToArray(), 0, message.Length, signature, 0);
        return signature;
    }

    /// <summary>Signs a ledger and puts it in an envelope.</summary>
    /// <param name="fields">The ledger fields.</param>
    /// <returns>The envelope bytes.</returns>
    public byte[] SignedEnvelope(LedgerFields fields)
    {
        byte[] ledger = MetadataFixtures.Ledger(fields);
        return MetadataFixtures.Envelope(ledger, Sign(ledger));
    }
}

using System;
using Kynex.Core.Updates;
using Org.BouncyCastle.Math.EC.Rfc8032;

namespace Kynex.Infrastructure.Updates;

/// <summary>
/// Verifies Ed25519 signatures over update metadata with the RFC 8032 code of BouncyCastle (UPD-001 step 3). It refuses a
/// signature with a scalar that is not reduced, and a public key that is not a valid point.
/// </summary>
public sealed class Ed25519MetadataVerifier : IMetadataSignatureVerifier
{
    /// <inheritdoc/>
    public bool Verify(ReadOnlySpan<byte> publicKey, ReadOnlySpan<byte> message, ReadOnlySpan<byte> signature)
    {
        if (publicKey.Length != Ed25519.PublicKeySize || signature.Length != Ed25519.SignatureSize)
        {
            return false;
        }

        byte[] messageBytes = message.ToArray();
        return Ed25519.Verify(signature.ToArray(), 0, publicKey.ToArray(), 0, messageBytes, 0, messageBytes.Length);
    }
}

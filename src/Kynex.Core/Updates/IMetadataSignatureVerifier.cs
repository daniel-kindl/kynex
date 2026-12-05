using System;

namespace Kynex.Core.Updates;

/// <summary>
/// Checks a detached Ed25519 signature over update metadata (UPD-001 step 3). The core has no Ed25519 implementation,
/// because .NET has none and the core takes no package. The infrastructure supplies one.
/// </summary>
public interface IMetadataSignatureVerifier
{
    /// <summary>Checks a signature.</summary>
    /// <param name="publicKey">The 32-byte Ed25519 public key.</param>
    /// <param name="message">The signed bytes.</param>
    /// <param name="signature">The 64-byte signature.</param>
    /// <returns>True only when the signature is valid for the key and the message.</returns>
    bool Verify(ReadOnlySpan<byte> publicKey, ReadOnlySpan<byte> message, ReadOnlySpan<byte> signature);
}

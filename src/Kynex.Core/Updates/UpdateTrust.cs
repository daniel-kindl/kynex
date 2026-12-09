using System;

namespace Kynex.Core.Updates;

/// <summary>
/// The pinned trust anchor of the updater (C-012, C-013): the canonical repository, the application ID, the Ed25519
/// public key of the update metadata signer and the SHA-256 fingerprint of the APK signing certificate. The metadata key
/// and the APK certificate are separate identities.
/// </summary>
public sealed class UpdateTrust
{
    private const int PUBLIC_KEY_BYTES = 32;

    /// <summary>Initializes a trust anchor.</summary>
    /// <param name="repository">The canonical repository as "owner/name".</param>
    /// <param name="applicationId">The Android application ID.</param>
    /// <param name="metadataPublicKey">The 32-byte Ed25519 public key, or empty when no key is pinned yet.</param>
    /// <param name="signingCertificateSha256">The APK certificate fingerprint in lowercase hex, or empty when none is pinned yet.</param>
    /// <exception cref="ArgumentException">A value has the wrong form.</exception>
    public UpdateTrust(string repository, string applicationId, ReadOnlySpan<byte> metadataPublicKey, string signingCertificateSha256)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(repository);
        ArgumentException.ThrowIfNullOrWhiteSpace(applicationId);
        ArgumentNullException.ThrowIfNull(signingCertificateSha256);
        string[] parts = repository.Split('/');
        if (parts.Length != 2 || parts[0].Length == 0 || parts[1].Length == 0)
        {
            throw new ArgumentException("The repository must be owner/name.", nameof(repository));
        }

        if (metadataPublicKey.Length is not 0 and not PUBLIC_KEY_BYTES)
        {
            throw new ArgumentException("An Ed25519 public key has 32 bytes.", nameof(metadataPublicKey));
        }

        if (signingCertificateSha256.Length != 0 && !MetadataText.IsSha256(signingCertificateSha256))
        {
            throw new ArgumentException("The fingerprint must be a SHA-256 in lowercase hex.", nameof(signingCertificateSha256));
        }

        Repository = repository;
        RepositoryOwner = parts[0];
        RepositoryName = parts[1];
        ApplicationId = applicationId;
        MetadataPublicKey = metadataPublicKey.ToArray();
        SigningCertificateSha256 = signingCertificateSha256;
    }

    /// <summary>
    /// Gets the production trust anchor: the owner's Ed25519 metadata key and the SHA-256 of the owner's APK signing
    /// certificate, both created on 2026-12-07. The private keys are secrets of the protected release environment. A new key
    /// needs a new app release, because an installed app trusts only the pins it was built with. The release operator steps in
    /// "docs/release/update-metadata.md" say how to pin them here.
    /// </summary>
    public static UpdateTrust Production { get; } = new(
        "daniel-kindl/kynex",
        "dev.danielkindl.kynex",
        Convert.FromBase64String("eKHsL2DOSqCiR3NyAPnA3Eq/bV45/XcVAA9mBg1R2G4="),
        "064aeaf5f5719d907b9b2c6e61ae1cfdb2a176a5f4f0dd211dca1db6e4c2becd");

    /// <summary>Gets the canonical repository as "owner/name".</summary>
    public string Repository { get; }

    /// <summary>Gets the owner part of the repository.</summary>
    public string RepositoryOwner { get; }

    /// <summary>Gets the name part of the repository.</summary>
    public string RepositoryName { get; }

    /// <summary>Gets the Android application ID.</summary>
    public string ApplicationId { get; }

    /// <summary>Gets the Ed25519 public key of the metadata signer.</summary>
    public ReadOnlyMemory<byte> MetadataPublicKey { get; }

    /// <summary>Gets the SHA-256 fingerprint of the APK signing certificate, in lowercase hex.</summary>
    public string SigningCertificateSha256 { get; }

    /// <summary>
    /// Gets how long after its issue time a revocation ledger can authorize a new installation (UPD-001 step 4). The
    /// default is 30 days.
    /// </summary>
    public TimeSpan RevocationFreshness { get; init; } = TimeSpan.FromDays(30);

    /// <summary>Gets a value indicating whether a metadata key and an APK certificate are pinned.</summary>
    public bool IsConfigured => MetadataPublicKey.Length == PUBLIC_KEY_BYTES && SigningCertificateSha256.Length != 0;
}

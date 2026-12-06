using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Kynex.Core.Updates;

/// <summary>
/// The signed revocation ledger (UPD-001 step 4, R-053). It names the release versions and the APK hashes that Kynex must
/// not offer. It has its own monotonic sequence and an issue time. It comes in an envelope with the canonical ledger bytes
/// and their Ed25519 signature, both in base64, so that one read gets both.
/// </summary>
public sealed class RevocationLedger
{
    private const int SCHEMA_VERSION = 1;
    private const int SIGNATURE_BYTES = 64;

    private static readonly long MaximumIssuedAt = DateTimeOffset.MaxValue.ToUnixTimeSeconds();

    private RevocationLedger(long sequence, DateTimeOffset issuedAt, IReadOnlyList<ReleaseVersion> revokedVersions, IReadOnlyList<string> revokedApkSha256, string digest, byte[] envelope)
    {
        Sequence = sequence;
        IssuedAt = issuedAt;
        RevokedVersions = revokedVersions;
        RevokedApkSha256 = revokedApkSha256;
        Digest = digest;
        Envelope = envelope;
    }

    /// <summary>Gets the largest accepted envelope, in bytes.</summary>
    public static int MaxBytes => 64 * 1024;

    /// <summary>Gets the monotonic ledger sequence.</summary>
    public long Sequence { get; }

    /// <summary>Gets the instant when the owner signed the ledger.</summary>
    public DateTimeOffset IssuedAt { get; }

    /// <summary>Gets the revoked release versions.</summary>
    public IReadOnlyList<ReleaseVersion> RevokedVersions { get; }

    /// <summary>Gets the revoked APK hashes, in lowercase hex.</summary>
    public IReadOnlyList<string> RevokedApkSha256 { get; }

    /// <summary>Gets the SHA-256 of the signed ledger bytes, in lowercase hex.</summary>
    public string Digest { get; }

    /// <summary>Gets the envelope bytes, to store them and to check them again later.</summary>
    public ReadOnlyMemory<byte> Envelope { get; }

    /// <summary>Authenticates and reads a ledger envelope.</summary>
    /// <param name="envelope">The envelope bytes.</param>
    /// <param name="trust">The pinned trust anchor.</param>
    /// <param name="verifier">The signature verifier.</param>
    /// <returns>The trusted ledger, or the reason for the rejection.</returns>
    public static MetadataResult<RevocationLedger> Read(ReadOnlySpan<byte> envelope, UpdateTrust trust, IMetadataSignatureVerifier verifier)
    {
        ArgumentNullException.ThrowIfNull(trust);
        ArgumentNullException.ThrowIfNull(verifier);
        if (envelope.Length > MaxBytes)
        {
            return MetadataResult.Rejected<RevocationLedger>(ReleaseRejection.Oversized);
        }

        byte[]? ledger;
        byte[]? signature;
        using (JsonDocument? document = CanonicalJson.Parse(envelope, MaxBytes))
        {
            if (document is null)
            {
                return MetadataResult.Rejected<RevocationLedger>(ReleaseRejection.NotCanonical);
            }

            JsonElement root = document.RootElement;
            ledger = MetadataText.HasExactly(root, "ledger", "signature") ? StrictBase64(MetadataText.Text(root, "ledger")) : null;
            signature = ledger is null ? null : StrictBase64(MetadataText.Text(root, "signature"));
        }

        return (ledger, signature) switch
        {
            (null, _) or (_, null) => MetadataResult.Rejected<RevocationLedger>(ReleaseRejection.Malformed),
            _ when signature.Length != SIGNATURE_BYTES || !verifier.Verify(trust.MetadataPublicKey.Span, ledger, signature)
                => MetadataResult.Rejected<RevocationLedger>(ReleaseRejection.InvalidSignature),
            _ => ReadLedger(ledger, envelope.ToArray(), trust),
        };
    }

    /// <summary>Returns true when the ledger revokes the version or the APK hash.</summary>
    /// <param name="version">The release version.</param>
    /// <param name="apkSha256">The APK SHA-256 in lowercase hex, or null when it is not known.</param>
    /// <returns>True when Kynex must not offer the release.</returns>
    public bool IsRevoked(ReleaseVersion version, string? apkSha256)
    {
        ArgumentNullException.ThrowIfNull(version);
        return RevokedVersions.Contains(version)
            || (apkSha256 is not null && RevokedApkSha256.Contains(apkSha256, StringComparer.Ordinal));
    }

    private static MetadataResult<RevocationLedger> ReadLedger(byte[] ledger, byte[] envelope, UpdateTrust trust)
    {
        using JsonDocument? document = CanonicalJson.Parse(ledger, MaxBytes);
        if (document is null)
        {
            return MetadataResult.Rejected<RevocationLedger>(ReleaseRejection.NotCanonical);
        }

        JsonElement root = document.RootElement;
        long? schema = MetadataText.Integer(root, "schemaVersion", long.MinValue, long.MaxValue);
        if (schema is null)
        {
            return MetadataResult.Rejected<RevocationLedger>(ReleaseRejection.Malformed);
        }

        if (schema != SCHEMA_VERSION)
        {
            return MetadataResult.Rejected<RevocationLedger>(ReleaseRejection.UnknownSchema);
        }

        if (!MetadataText.HasExactly(root, "apkSha256", "issuedAt", "repository", "schemaVersion", "sequence", "versions"))
        {
            return MetadataResult.Rejected<RevocationLedger>(ReleaseRejection.Malformed);
        }

        long? sequence = MetadataText.Integer(root, "sequence", 1, long.MaxValue);
        long? issuedAt = MetadataText.Integer(root, "issuedAt", 1, MaximumIssuedAt);
        string? repository = MetadataText.Text(root, "repository");
        IReadOnlyList<string>? versionTexts = MetadataText.DistinctTexts(root, "versions");
        IReadOnlyList<string>? hashes = MetadataText.DistinctTexts(root, "apkSha256");
        ReleaseVersion?[] versions = versionTexts is null ? [] : [.. versionTexts.Select(ReleaseVersion.Parse)];
        bool malformed = sequence is null || issuedAt is null || repository is null || versionTexts is null || hashes is null
            || versions.Any(version => version is null) || !hashes.All(MetadataText.IsSha256);
        return malformed switch
        {
            true => MetadataResult.Rejected<RevocationLedger>(ReleaseRejection.Malformed),
            _ when !string.Equals(repository, trust.Repository, StringComparison.Ordinal)
                => MetadataResult.Rejected<RevocationLedger>(ReleaseRejection.ForeignRepository),
            _ => MetadataResult.Trusted(new RevocationLedger(
                sequence!.Value,
                DateTimeOffset.FromUnixTimeSeconds(issuedAt!.Value),
                [.. versions.Select(version => version!)],
                hashes!,
                MetadataText.Sha256(ledger),
                envelope)),
        };
    }

    private static byte[]? StrictBase64(string? text)
    {
        if (string.IsNullOrEmpty(text))
        {
            return null;
        }

        byte[] buffer = new byte[text.Length];
        if (!Convert.TryFromBase64String(text, buffer, out int written))
        {
            return null;
        }

        byte[] bytes = buffer[..written];
        return string.Equals(Convert.ToBase64String(bytes), text, StringComparison.Ordinal) ? bytes : null;
    }

}

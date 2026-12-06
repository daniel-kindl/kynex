using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Kynex.Core.Updates;

/// <summary>
/// The signed update manifest of one stable release (UPD-001 step 2). Kynex trusts it only after the detached Ed25519
/// signature over its exact bytes verifies with the pinned key (C-013), and the bytes are canonical.
/// </summary>
public sealed class UpdateManifest
{
    private const int SCHEMA_VERSION = 1;
    private const int SIGNATURE_BYTES = 64;
    private const int MINIMUM_SDK = 36;
    private const int MAXIMUM_SDK = 1000;
    private const long MAXIMUM_VERSION_CODE = 2_100_000_000;
    private const int MAXIMUM_NAME_LENGTH = 128;
    private const string APK_EXTENSION = ".apk";

    private static readonly string[] KnownAbis = ["arm64-v8a", "armeabi-v7a", "x86", "x86_64"];

    private UpdateManifest(
        string repository,
        string tag,
        ReleaseVersion version,
        int versionCode,
        string applicationId,
        int minSdk,
        IReadOnlyList<string> abis,
        ApkIdentity apk,
        string signingCertificateSha256,
        long sequence,
        string digest)
    {
        Repository = repository;
        Tag = tag;
        Version = version;
        VersionCode = versionCode;
        ApplicationId = applicationId;
        MinSdk = minSdk;
        Abis = abis;
        ApkName = apk.Name;
        ApkSize = apk.Size;
        ApkSha256 = apk.Sha256;
        SigningCertificateSha256 = signingCertificateSha256;
        Sequence = sequence;
        Digest = digest;
    }

    /// <summary>Gets the largest accepted manifest, in bytes.</summary>
    public static int MaxBytes => 64 * 1024;

    /// <summary>Gets the largest accepted APK, in bytes.</summary>
    public static long MaxApkBytes => 512L * 1024 * 1024;

    /// <summary>Gets the repository as "owner/name".</summary>
    public string Repository { get; }

    /// <summary>Gets the release tag, "v" and the version.</summary>
    public string Tag { get; }

    /// <summary>Gets the release version.</summary>
    public ReleaseVersion Version { get; }

    /// <summary>Gets the Android version code.</summary>
    public int VersionCode { get; }

    /// <summary>Gets the Android application ID.</summary>
    public string ApplicationId { get; }

    /// <summary>Gets the lowest Android SDK level that the APK supports.</summary>
    public int MinSdk { get; }

    /// <summary>Gets the ABIs that the universal APK supports.</summary>
    public IReadOnlyList<string> Abis { get; }

    /// <summary>Gets the file name of the APK asset.</summary>
    public string ApkName { get; }

    /// <summary>Gets the size of the APK, in bytes.</summary>
    public long ApkSize { get; }

    /// <summary>Gets the SHA-256 of the APK, in lowercase hex.</summary>
    public string ApkSha256 { get; }

    /// <summary>Gets the SHA-256 fingerprint of the APK signing certificate, in lowercase hex.</summary>
    public string SigningCertificateSha256 { get; }

    /// <summary>Gets the monotonic metadata sequence.</summary>
    public long Sequence { get; }

    /// <summary>Gets the SHA-256 of the signed manifest bytes, in lowercase hex.</summary>
    public string Digest { get; }

    /// <summary>Authenticates and reads a manifest.</summary>
    /// <param name="manifest">The manifest bytes.</param>
    /// <param name="signature">The detached 64-byte Ed25519 signature.</param>
    /// <param name="trust">The pinned trust anchor.</param>
    /// <param name="verifier">The signature verifier.</param>
    /// <returns>The trusted manifest, or the reason for the rejection.</returns>
    public static MetadataResult<UpdateManifest> Read(ReadOnlySpan<byte> manifest, ReadOnlySpan<byte> signature, UpdateTrust trust, IMetadataSignatureVerifier verifier)
    {
        ArgumentNullException.ThrowIfNull(trust);
        ArgumentNullException.ThrowIfNull(verifier);
        if (manifest.Length > MaxBytes)
        {
            return MetadataResult.Rejected<UpdateManifest>(ReleaseRejection.Oversized);
        }

        if (signature.Length != SIGNATURE_BYTES || !verifier.Verify(trust.MetadataPublicKey.Span, manifest, signature))
        {
            return MetadataResult.Rejected<UpdateManifest>(ReleaseRejection.InvalidSignature);
        }

        using JsonDocument? document = CanonicalJson.Parse(manifest, MaxBytes);
        if (document is null)
        {
            return MetadataResult.Rejected<UpdateManifest>(ReleaseRejection.NotCanonical);
        }

        JsonElement root = document.RootElement;
        long? schema = MetadataText.Integer(root, "schemaVersion", long.MinValue, long.MaxValue);
        if (schema is null)
        {
            return MetadataResult.Rejected<UpdateManifest>(ReleaseRejection.Malformed);
        }

        if (schema != SCHEMA_VERSION)
        {
            return MetadataResult.Rejected<UpdateManifest>(ReleaseRejection.UnknownSchema);
        }

        UpdateManifest? read = ReadFields(root, MetadataText.Sha256(manifest));
        return read is null ? MetadataResult.Rejected<UpdateManifest>(ReleaseRejection.Malformed) : Check(read, trust);
    }

    private static MetadataResult<UpdateManifest> Check(UpdateManifest manifest, UpdateTrust trust)
    {
        ReleaseRejection? rejection = manifest switch
        {
            _ when !string.Equals(manifest.Repository, trust.Repository, StringComparison.Ordinal) => ReleaseRejection.ForeignRepository,
            _ when !string.Equals(manifest.ApplicationId, trust.ApplicationId, StringComparison.Ordinal) => ReleaseRejection.ForeignApplication,
            _ when !string.Equals(manifest.Tag, "v" + manifest.Version, StringComparison.Ordinal) => ReleaseRejection.ConflictingMetadata,
            _ when !string.Equals(manifest.SigningCertificateSha256, trust.SigningCertificateSha256, StringComparison.Ordinal) => ReleaseRejection.ForeignCertificate,
            _ => null,
        };
        return rejection is null ? MetadataResult.Trusted(manifest) : MetadataResult.Rejected<UpdateManifest>(rejection.Value);
    }

    private static UpdateManifest? ReadFields(JsonElement root, string digest)
    {
        if (!MetadataText.HasExactly(root, "abis", "apk", "applicationId", "minSdk", "repository", "schemaVersion", "sequence", "signingCertificateSha256", "tag", "version", "versionCode")
            || !root.TryGetProperty("apk", out JsonElement apkElement))
        {
            return null;
        }

        ApkIdentity? apk = ReadApk(apkElement);
        string? repository = MetadataText.Text(root, "repository");
        string? tag = MetadataText.Text(root, "tag");
        ReleaseVersion? version = ReleaseVersion.Parse(MetadataText.Text(root, "version"));
        long? versionCode = MetadataText.Integer(root, "versionCode", 1, MAXIMUM_VERSION_CODE);
        string? applicationId = MetadataText.Text(root, "applicationId");
        long? minSdk = MetadataText.Integer(root, "minSdk", MINIMUM_SDK, MAXIMUM_SDK);
        IReadOnlyList<string>? abis = MetadataText.DistinctTexts(root, "abis");
        string? certificate = MetadataText.Text(root, "signingCertificateSha256");
        long? sequence = MetadataText.Integer(root, "sequence", 1, long.MaxValue);

        bool valid = apk is not null && repository is not null && tag is not null && version is not null && versionCode is not null
            && applicationId is not null && minSdk is not null && abis is { Count: > 0 } && abis.All(abi => KnownAbis.Contains(abi, StringComparer.Ordinal))
            && MetadataText.IsSha256(certificate) && sequence is not null;
        return valid
            ? new UpdateManifest(repository!, tag!, version!, (int)versionCode!.Value, applicationId!, (int)minSdk!.Value, abis!, apk!, certificate!, sequence!.Value, digest)
            : null;
    }

    private static ApkIdentity? ReadApk(JsonElement apk)
    {
        if (!MetadataText.HasExactly(apk, "name", "sha256", "size"))
        {
            return null;
        }

        string? name = MetadataText.Text(apk, "name");
        string? sha256 = MetadataText.Text(apk, "sha256");
        long? size = MetadataText.Integer(apk, "size", 1, MaxApkBytes);
        return IsApkName(name) && MetadataText.IsSha256(sha256) && size is not null ? new ApkIdentity(name!, size.Value, sha256!) : null;
    }

    private static bool IsApkName(string? name)
    {
        return name is not null
            && name.Length > APK_EXTENSION.Length
            && name.Length <= MAXIMUM_NAME_LENGTH
            && name[0] != '.'
            && name.EndsWith(APK_EXTENSION, StringComparison.Ordinal)
            && name.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_');
    }

    private sealed record ApkIdentity(string Name, long Size, string Sha256);
}

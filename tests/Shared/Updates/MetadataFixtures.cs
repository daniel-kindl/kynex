using System;
using System.Globalization;
using System.Linq;
using System.Text;
using Kynex.Core.Updates;

namespace Kynex.Tests.Updates;

/// <summary>
/// Writes update metadata in the canonical form for tests: no whitespace and the keys in ordinal order. The values are
/// synthetic. No production key signs them.
/// </summary>
internal static class MetadataFixtures
{
    public static string Repository => "daniel-kindl/kynex";

    public static string ApplicationId => "dev.danielkindl.kynex";

    public static string CertificateSha256 { get; } = new('c', 64);

    /// <summary>Gets a trust anchor of the production repository with no pinned key and no pinned certificate.</summary>
    public static UpdateTrust Unpinned { get; } = new(Repository, ApplicationId, [], string.Empty);

    /// <summary>Returns the SHA-256 that the fixtures use for the APK of a version.</summary>
    /// <param name="version">The version.</param>
    /// <returns>The hash in lowercase hex.</returns>
    public static string ApkSha256(string version)
    {
        byte[] hash = System.Security.Cryptography.SHA256.HashData(Encoding.ASCII.GetBytes("apk " + version));
        return Convert.ToHexStringLower(hash);
    }

    public static string ApkName(string version)
    {
        return "kynex-" + version + ".apk";
    }

    public static long ApkSize(string version)
    {
        return 1_000_000 + version.Length;
    }

    public static byte[] Manifest(ManifestFields fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        string abis = string.Join(',', fields.Abis.Select(Quote));
        string json = "{"
            + "\"abis\":[" + abis + "],"
            + "\"apk\":{\"name\":" + Quote(fields.ApkName) + ",\"sha256\":" + Quote(fields.ApkSha256) + ",\"size\":" + Number(fields.ApkSize) + "},"
            + "\"applicationId\":" + Quote(fields.ApplicationId) + ","
            + "\"minSdk\":" + Number(fields.MinSdk) + ","
            + "\"repository\":" + Quote(fields.Repository) + ","
            + "\"schemaVersion\":" + Number(fields.SchemaVersion) + ","
            + "\"sequence\":" + Number(fields.Sequence) + ","
            + "\"signingCertificateSha256\":" + Quote(fields.SigningCertificateSha256) + ","
            + "\"tag\":" + Quote(fields.Tag) + ","
            + "\"version\":" + Quote(fields.Version) + ","
            + "\"versionCode\":" + Number(fields.VersionCode)
            + "}";
        return Encoding.ASCII.GetBytes(json);
    }

    public static byte[] Ledger(LedgerFields fields)
    {
        ArgumentNullException.ThrowIfNull(fields);
        string json = "{"
            + "\"apkSha256\":[" + string.Join(',', fields.ApkSha256.Select(Quote)) + "],"
            + "\"issuedAt\":" + Number(fields.IssuedAt.ToUnixTimeSeconds()) + ","
            + "\"repository\":" + Quote(fields.Repository) + ","
            + "\"schemaVersion\":" + Number(fields.SchemaVersion) + ","
            + "\"sequence\":" + Number(fields.Sequence) + ","
            + "\"versions\":[" + string.Join(',', fields.Versions.Select(Quote)) + "]"
            + "}";
        return Encoding.ASCII.GetBytes(json);
    }

    public static byte[] Envelope(byte[] ledger, byte[] signature)
    {
        string json = "{\"ledger\":" + Quote(Convert.ToBase64String(ledger)) + ",\"signature\":" + Quote(Convert.ToBase64String(signature)) + "}";
        return Encoding.ASCII.GetBytes(json);
    }

    private static string Quote(string value)
    {
        return "\"" + value + "\"";
    }

    private static string Number(long value)
    {
        return value.ToString(CultureInfo.InvariantCulture);
    }
}

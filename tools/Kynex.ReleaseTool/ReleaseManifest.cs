using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Kynex.Core.Updates;

namespace Kynex.ReleaseTool;

/// <summary>
/// Writes the manifest source of a signed APK in the canonical form. The sign job of the release workflow signs it with the
/// metadata key after the owner approves the protected environment.
/// </summary>
internal static class ReleaseManifest
{
    private const int SCHEMA_VERSION = 1;

    /// <summary>The ABIs that a universal Kynex APK must have.</summary>
    private static readonly string[] UniversalAbis = ["arm64-v8a", "x86_64"];

    /// <summary>Checks the signed APK against the release input and the pins, and writes the manifest source.</summary>
    /// <param name="apk">The identity of the signed APK.</param>
    /// <param name="badging">The facts from aapt2, or null when aapt2 gave none.</param>
    /// <param name="signers">The certificate digests from apksigner.</param>
    /// <param name="input">The release input and the sequence.</param>
    /// <param name="trust">The pins.</param>
    /// <returns>The manifest source, or the problems.</returns>
    public static ManifestDraft Create(ApkFile apk, ApkBadging? badging, IReadOnlyList<string> signers, ReleaseInput input, UpdateTrust trust)
    {
        ArgumentNullException.ThrowIfNull(apk);
        ArgumentNullException.ThrowIfNull(signers);
        ArgumentNullException.ThrowIfNull(input);
        ArgumentNullException.ThrowIfNull(trust);
        if (badging is null)
        {
            return new ManifestDraft(Bytes: null, [ReleaseProblem.BadgingUnreadable]);
        }

        List<ReleaseProblem> problems = [.. SignerProblems(signers, trust)];
        if (!string.Equals(badging.PackageName, trust.ApplicationId, StringComparison.Ordinal))
        {
            problems.Add(ReleaseProblem.ForeignApplication);
        }

        if (!string.Equals(badging.VersionName, input.Version, StringComparison.Ordinal) || badging.VersionCode != input.VersionCode)
        {
            problems.Add(ReleaseProblem.VersionMismatch);
        }

        if (!UniversalAbis.All(abi => badging.Abis.Contains(abi, StringComparer.Ordinal)))
        {
            problems.Add(ReleaseProblem.NotUniversal);
        }

        if (!string.Equals(apk.Name, ApkName(input.Version), StringComparison.Ordinal))
        {
            problems.Add(ReleaseProblem.ApkName);
        }

        return problems.Count != 0 ? new ManifestDraft(Bytes: null, problems) : new ManifestDraft(Write(apk, badging, input, trust), []);
    }

    /// <summary>Returns the file name of the APK asset of a version.</summary>
    /// <param name="version">The version, with no "v".</param>
    /// <returns>The file name.</returns>
    public static string ApkName(string version)
    {
        return "kynex-" + version + ".apk";
    }

    /// <summary>Checks that the APK has exactly one signer, and that it is the pinned certificate.</summary>
    /// <param name="signers">The certificate digests from apksigner.</param>
    /// <param name="trust">The pins.</param>
    /// <returns>The problems.</returns>
    public static List<ReleaseProblem> SignerProblems(IReadOnlyList<string> signers, UpdateTrust trust)
    {
        ArgumentNullException.ThrowIfNull(signers);
        ArgumentNullException.ThrowIfNull(trust);
        return signers switch
        {
            [string only] when string.Equals(only, trust.SigningCertificateSha256, StringComparison.Ordinal) => [],
            [_] => [ReleaseProblem.ForeignCertificate],
            _ => [ReleaseProblem.NotOneSigner],
        };
    }

    /// <summary>
    /// Writes the manifest with no whitespace and each key in ordinal order, as "jq -cSj ." does. The writer escapes no
    /// character of these values, because each value is ASCII with no quote and no backslash.
    /// </summary>
    /// <param name="apk">The identity of the signed APK.</param>
    /// <param name="badging">The facts from aapt2.</param>
    /// <param name="input">The release input and the sequence.</param>
    /// <param name="trust">The pins.</param>
    /// <returns>The manifest bytes.</returns>
    private static byte[] Write(ApkFile apk, ApkBadging badging, ReleaseInput input, UpdateTrust trust)
    {
        using MemoryStream buffer = new();
        using (Utf8JsonWriter json = new(buffer))
        {
            json.WriteStartObject();
            json.WriteStartArray("abis");
            foreach (string abi in badging.Abis)
            {
                json.WriteStringValue(abi);
            }

            json.WriteEndArray();
            json.WriteStartObject("apk");
            json.WriteString("name", apk.Name);
            json.WriteString("sha256", apk.Sha256);
            json.WriteNumber("size", apk.Size);
            json.WriteEndObject();
            json.WriteString("applicationId", trust.ApplicationId);
            json.WriteNumber("minSdk", badging.MinSdk);
            json.WriteString("repository", trust.Repository);
            json.WriteNumber("schemaVersion", SCHEMA_VERSION);
            json.WriteNumber("sequence", input.Sequence);
            json.WriteString("signingCertificateSha256", trust.SigningCertificateSha256);
            json.WriteString("tag", "v" + input.Version);
            json.WriteString("version", input.Version);
            json.WriteNumber("versionCode", input.VersionCode);
            json.WriteEndObject();
        }

        return buffer.ToArray();
    }
}

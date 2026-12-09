using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Kynex.Core.Updates;

namespace Kynex.ReleaseTool;

/// <summary>
/// Checks the assets of a release before the workflow publishes them (AC-051, UPD-001 step 9). The folder must have exactly
/// one APK, the manifest, its signature and the revocation ledger, and the release must have notes. The manifest and the
/// ledger must verify with the pins, the APK must be the APK of the manifest, and the ledger must not revoke the release.
/// </summary>
internal static class ReleaseCheck
{
    private const string APK_EXTENSION = ".apk";

    private static readonly string[] MetadataAssets = [ReleaseCatalog.ManifestAssetName, ReleaseCatalog.SignatureAssetName, ReleaseCatalog.LedgerAssetName];

    /// <summary>Checks the assets of a release.</summary>
    /// <param name="draft">The folder with the assets, the tag and the notes.</param>
    /// <param name="badging">The facts of its APK from aapt2, or null when aapt2 gave none.</param>
    /// <param name="signers">The certificate digests of its APK from apksigner.</param>
    /// <param name="trust">The pins.</param>
    /// <param name="verifier">The signature verifier.</param>
    /// <returns>The problems. An empty list means that the release is complete.</returns>
    public static IReadOnlyList<ReleaseProblem> Run(ReleaseDraft draft, ApkBadging? badging, IReadOnlyList<string> signers, UpdateTrust trust, IMetadataSignatureVerifier verifier)
    {
        ArgumentNullException.ThrowIfNull(draft);
        ArgumentNullException.ThrowIfNull(signers);
        ArgumentNullException.ThrowIfNull(trust);
        ArgumentNullException.ThrowIfNull(verifier);
        List<ReleaseProblem> problems = [.. AssetProblems(draft.Folder, out string? apkPath)];
        if (string.IsNullOrWhiteSpace(draft.Notes))
        {
            problems.Add(ReleaseProblem.NoReleaseNotes);
        }

        if (problems.Contains(ReleaseProblem.MissingAsset) || apkPath is null)
        {
            return problems;
        }

        UpdateManifest? manifest = UpdateManifest.Read(Read(draft.Folder, ReleaseCatalog.ManifestAssetName), Read(draft.Folder, ReleaseCatalog.SignatureAssetName), trust, verifier).Value;
        if (manifest is null)
        {
            problems.Add(ReleaseProblem.ManifestInvalid);
            return problems;
        }

        problems.AddRange(ManifestProblems(manifest, draft.Tag, ApkFile.Read(apkPath), badging));
        problems.AddRange(ReleaseManifest.SignerProblems(signers, trust));
        RevocationLedger? ledger = RevocationLedger.Read(Read(draft.Folder, ReleaseCatalog.LedgerAssetName), trust, verifier).Value;
        if (ledger is null)
        {
            problems.Add(ReleaseProblem.LedgerInvalid);
        }
        else if (ledger.IsRevoked(manifest.Version, manifest.ApkSha256))
        {
            problems.Add(ReleaseProblem.Revoked);
        }

        return problems;
    }

    private static List<ReleaseProblem> AssetProblems(string folder, out string? apkPath)
    {
        string[] names = [.. Directory.EnumerateFileSystemEntries(folder).Select(static path => Path.GetFileName(path))];
        string[] apks = [.. names.Where(static name => name.EndsWith(APK_EXTENSION, StringComparison.OrdinalIgnoreCase))];
        apkPath = apks.Length == 1 ? Path.Combine(folder, apks[0]) : null;
        List<ReleaseProblem> problems = [];
        if (apks.Length != 1)
        {
            problems.Add(ReleaseProblem.NotOneApk);
        }

        if (!MetadataAssets.All(asset => names.Contains(asset, StringComparer.Ordinal)))
        {
            problems.Add(ReleaseProblem.MissingAsset);
        }

        if (names.Except(apks, StringComparer.Ordinal).Except(MetadataAssets, StringComparer.Ordinal).Any())
        {
            problems.Add(ReleaseProblem.ExtraAsset);
        }

        return problems;
    }

    private static IEnumerable<ReleaseProblem> ManifestProblems(UpdateManifest manifest, string tag, ApkFile apk, ApkBadging? badging)
    {
        if (!string.Equals(manifest.Tag, tag, StringComparison.Ordinal))
        {
            yield return ReleaseProblem.TagMismatch;
        }

        if (!string.Equals(manifest.ApkName, apk.Name, StringComparison.Ordinal) || manifest.ApkSize != apk.Size || !string.Equals(manifest.ApkSha256, apk.Sha256, StringComparison.Ordinal))
        {
            yield return ReleaseProblem.ApkMismatch;
        }

        if (badging is null)
        {
            yield return ReleaseProblem.BadgingUnreadable;
        }
        else if (!Agrees(manifest, badging))
        {
            yield return ReleaseProblem.ManifestMismatch;
        }
    }

    private static bool Agrees(UpdateManifest manifest, ApkBadging badging)
    {
        return string.Equals(badging.PackageName, manifest.ApplicationId, StringComparison.Ordinal)
            && badging.VersionCode == manifest.VersionCode
            && string.Equals(badging.VersionName, manifest.Version.ToString(), StringComparison.Ordinal)
            && badging.MinSdk == manifest.MinSdk
            && badging.Abis.Order(StringComparer.Ordinal).SequenceEqual(manifest.Abis.Order(StringComparer.Ordinal), StringComparer.Ordinal);
    }

    private static byte[] Read(string folder, string name)
    {
        return File.ReadAllBytes(Path.Combine(folder, name));
    }
}

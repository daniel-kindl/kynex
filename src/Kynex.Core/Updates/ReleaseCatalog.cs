using System;
using System.Collections.Generic;
using System.Linq;

namespace Kynex.Core.Updates;

/// <summary>
/// Applies the release rules of UPD-001 steps 1, 2 and 9. Only a published stable release of the canonical repository with
/// exactly one APK, the manifest, the manifest signature and the revocation ledger, all uploaded at their official URLs,
/// can be a candidate. Kynex offers a candidate only when its signed manifest matches the release, keeps the sequence
/// order, is not revoked, is newer than the installed app and fits the device.
/// </summary>
public static class ReleaseCatalog
{
    private const string APK_EXTENSION = ".apk";

    /// <summary>Gets the file name of the manifest asset.</summary>
    public static string ManifestAssetName => "kynex-manifest.json";

    /// <summary>Gets the file name of the detached manifest signature asset.</summary>
    public static string SignatureAssetName => "kynex-manifest.json.sig";

    /// <summary>Gets the file name of the revocation ledger asset.</summary>
    public static string LedgerAssetName => "kynex-revocations.json";

    /// <summary>Selects the stable releases that can be candidates.</summary>
    /// <param name="releases">The published releases, in any order.</param>
    /// <param name="trust">The pinned trust anchor.</param>
    /// <returns>The candidates, highest version first, and the ignored releases.</returns>
    public static ReleaseCatalogResult Read(IEnumerable<PublishedRelease> releases, UpdateTrust trust)
    {
        ArgumentNullException.ThrowIfNull(releases);
        ArgumentNullException.ThrowIfNull(trust);
        List<StableRelease> candidates = [];
        List<RejectedRelease> rejected = [];
        foreach (PublishedRelease release in releases)
        {
            (StableRelease? stable, ReleaseRejection? rejection) = ReadOne(release, trust);
            if (stable is not null)
            {
                candidates.Add(stable);
            }
            else
            {
                rejected.Add(new RejectedRelease(release.Tag, rejection!.Value));
            }
        }

        return new ReleaseCatalogResult([.. candidates.OrderByDescending(candidate => candidate.Version)], rejected);
    }

    /// <summary>Evaluates a candidate with its manifest.</summary>
    /// <param name="release">The candidate.</param>
    /// <param name="manifest">The result of reading its manifest.</param>
    /// <param name="context">What Kynex knows.</param>
    /// <returns>The verdict.</returns>
    internal static ReleaseVerdict Evaluate(StableRelease release, MetadataResult<UpdateManifest> manifest, ReleaseContext context)
    {
        ArgumentNullException.ThrowIfNull(release);
        ArgumentNullException.ThrowIfNull(manifest);
        ArgumentNullException.ThrowIfNull(context);
        UpdateManifest? read = manifest.Value;
        ReleaseRejection? rejection = read is null ? manifest.Rejection : Check(release, read, context);
        return new ReleaseVerdict(release, read, rejection);
    }

    /// <summary>Returns the official download URL of an asset of the canonical repository.</summary>
    /// <param name="trust">The pinned trust anchor.</param>
    /// <param name="tag">The release tag.</param>
    /// <param name="assetName">The asset file name.</param>
    /// <returns>The URL.</returns>
    public static Uri DownloadUri(UpdateTrust trust, string tag, string assetName)
    {
        ArgumentNullException.ThrowIfNull(trust);
        return new Uri(
            "https://github.com/" + trust.RepositoryOwner + "/" + trust.RepositoryName + "/releases/download/"
            + Uri.EscapeDataString(tag) + "/" + Uri.EscapeDataString(assetName));
    }

    /// <summary>Checks a verified manifest against what Kynex knows, with no release to match.</summary>
    /// <param name="manifest">The verified manifest.</param>
    /// <param name="context">What Kynex knows.</param>
    /// <returns>Null when Kynex can offer the release, else the reason.</returns>
    internal static ReleaseRejection? CheckManifest(UpdateManifest manifest, ReleaseContext context)
    {
        InstalledRelease installed = context.Installed;
        return manifest switch
        {
            _ when TrustedManifest.Check(context.TrustedManifest, manifest) is { } order => order,
            _ when context.Ledger?.IsRevoked(manifest.Version, manifest.ApkSha256) == true => ReleaseRejection.Revoked,
            _ when manifest.Version <= installed.Version || manifest.VersionCode <= installed.VersionCode => ReleaseRejection.NotNewer,
            _ when manifest.MinSdk > installed.SdkLevel || !manifest.Abis.Intersect(installed.Abis, StringComparer.Ordinal).Any()
                => ReleaseRejection.Incompatible,
            _ => null,
        };
    }

    private static ReleaseRejection? Check(StableRelease release, UpdateManifest manifest, ReleaseContext context)
    {
        string? digest = release.Apk.Digest;
        return manifest switch
        {
            _ when !string.Equals(manifest.Tag, release.Release.Tag, StringComparison.Ordinal) || manifest.Version != release.Version
                => ReleaseRejection.ConflictingMetadata,
            _ when !string.Equals(manifest.ApkName, release.Apk.Name, StringComparison.Ordinal)
                || manifest.ApkSize != release.Apk.Size
                || (digest is not null && !string.Equals(digest, "sha256:" + manifest.ApkSha256, StringComparison.OrdinalIgnoreCase))
                => ReleaseRejection.AssetMismatch,
            _ => CheckManifest(manifest, context),
        };
    }

    private static (StableRelease? Stable, ReleaseRejection? Rejection) ReadOne(PublishedRelease release, UpdateTrust trust)
    {
        if (release.IsDraft || release.IsPrerelease)
        {
            return (null, ReleaseRejection.NotStable);
        }

        ReleaseVersion? version = release.Tag is ['v', ..] ? ReleaseVersion.Parse(release.Tag[1..]) : null;
        if (version is null)
        {
            return (null, ReleaseRejection.InvalidTag);
        }

        string apiPrefix = "https://api.github.com/repos/" + trust.RepositoryOwner + "/" + trust.RepositoryName + "/releases/";
        if (!release.ApiUri.AbsoluteUri.StartsWith(apiPrefix, StringComparison.OrdinalIgnoreCase))
        {
            return (null, ReleaseRejection.ForeignRepository);
        }

        ReleaseAsset[] apks = [.. release.Assets.Where(asset => asset.Name.EndsWith(APK_EXTENSION, StringComparison.OrdinalIgnoreCase))];
        ReleaseAsset? manifest = Single(release, ManifestAssetName);
        ReleaseAsset? signature = Single(release, SignatureAssetName);
        ReleaseAsset? ledger = Single(release, LedgerAssetName);
        if (apks.Length != 1 || manifest is null || signature is null || ledger is null)
        {
            return (null, ReleaseRejection.Incomplete);
        }

        ReleaseAsset[] required = [apks[0], manifest, signature, ledger];
        if (!required.All(asset => asset.IsUploaded))
        {
            return (null, ReleaseRejection.AssetNotUploaded);
        }

        bool official = required.All(asset => string.Equals(
            asset.DownloadUri.AbsoluteUri,
            DownloadUri(trust, release.Tag, asset.Name).AbsoluteUri,
            StringComparison.OrdinalIgnoreCase));
        return official
            ? (new StableRelease(release, version, apks[0], manifest, signature, ledger), null)
            : (null, ReleaseRejection.ForeignAsset);
    }

    private static ReleaseAsset? Single(PublishedRelease release, string name)
    {
        ReleaseAsset[] matches = [.. release.Assets.Where(asset => string.Equals(asset.Name, name, StringComparison.Ordinal))];
        return matches.Length == 1 ? matches[0] : null;
    }
}

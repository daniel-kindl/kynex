using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;

namespace Kynex.Core.Tests.Updates;

/// <summary>Builds published releases in the portable form, as the release source gives them.</summary>
internal static class ReleaseFixtures
{
    public static InstalledRelease Installed(string version = "1.0.0", int versionCode = 10)
    {
        return new InstalledRelease(ReleaseVersion.Parse(version)!, versionCode, 36, ["arm64-v8a"]);
    }

    public static PublishedRelease Complete(string version, string? tag = null)
    {
        ArgumentNullException.ThrowIfNull(version);
        string releaseTag = tag ?? ("v" + version);
        return new PublishedRelease(
            new Uri("https://api.github.com/repos/daniel-kindl/kynex/releases/" + version.Replace(".", string.Empty, StringComparison.Ordinal)),
            releaseTag,
            IsDraft: false,
            IsPrerelease: false,
            [
                Asset(releaseTag, MetadataFixtures.ApkName(version), MetadataFixtures.ApkSize(version), "sha256:" + MetadataFixtures.ApkSha256(version)),
                Asset(releaseTag, ReleaseCatalog.ManifestAssetName, 900, digest: null),
                Asset(releaseTag, ReleaseCatalog.SignatureAssetName, 64, digest: null),
                Asset(releaseTag, ReleaseCatalog.LedgerAssetName, 400, digest: null),
            ]);
    }

    public static ReleaseAsset Asset(string tag, string name, long size, string? digest)
    {
        return new ReleaseAsset(name, size, IsUploaded: true, digest, new Uri("https://github.com/daniel-kindl/kynex/releases/download/" + tag + "/" + name));
    }

    public static PublishedRelease WithoutAsset(this PublishedRelease release, string name)
    {
        return release with { Assets = [.. release.Assets.Where(asset => !string.Equals(asset.Name, name, StringComparison.Ordinal))] };
    }

    public static PublishedRelease WithAsset(this PublishedRelease release, ReleaseAsset asset)
    {
        return release with { Assets = [.. release.Assets, asset] };
    }

    public static PublishedRelease ChangeAsset(this PublishedRelease release, string name, Func<ReleaseAsset, ReleaseAsset> change)
    {
        return release with { Assets = [.. release.Assets.Select(asset => string.Equals(asset.Name, name, StringComparison.Ordinal) ? change(asset) : asset)] };
    }

    public static IReadOnlyList<string> Tags(this IEnumerable<StableRelease> releases)
    {
        return [.. releases.Select(release => release.Release.Tag)];
    }
}

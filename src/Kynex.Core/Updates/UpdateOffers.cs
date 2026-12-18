using System;
using System.Linq;

namespace Kynex.Core.Updates;

/// <summary>R20: decides whether a release is an update for the installed app.</summary>
public static class UpdateOffers
{
    /// <summary>
    /// Offers the release only when it is not a draft or a pre-release, its tag is "vX.Y.Z" with a version code higher
    /// than the installed one, and it has exactly one asset "kynex-X.Y.Z.apk" that is not empty.
    /// </summary>
    /// <param name="release">The latest release.</param>
    /// <param name="installedVersionCode">The version code of the installed app.</param>
    /// <returns>The offer, or null when the release is not an update.</returns>
    public static UpdateOffer? Choose(PublishedRelease release, long installedVersionCode)
    {
        ArgumentNullException.ThrowIfNull(release);
        if (release.IsDraft || release.IsPrerelease || release.Tag is not ['v', .. string number])
        {
            return null;
        }

        ReleaseVersion? version = ReleaseVersion.Parse(number);
        if (version?.HasVersionCode != true || version.VersionCode <= installedVersionCode)
        {
            return null;
        }

        string name = "kynex-" + version + ".apk";
        ReleaseAsset[] apks = [.. release.Assets.Where(asset => string.Equals(asset.Name, name, StringComparison.Ordinal))];
        return apks is [{ Size: > 0 } apk] ? new UpdateOffer(version, version.VersionCode, apk) : null;
    }
}

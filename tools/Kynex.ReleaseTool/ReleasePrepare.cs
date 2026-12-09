using System;
using System.Collections.Generic;
using System.Linq;

namespace Kynex.ReleaseTool;

/// <summary>
/// Prepares a one-button release, as the PrepareRelease tool of Folium does. It selects the next version from the latest
/// vX.Y.Z tag that HEAD contains, or from the project version when there is no tag. It writes the new version and version
/// code to the Android project, and moves the Unreleased entries of the changelog under the new version. The entries are
/// also the release notes. It refuses a release with no commit since the tag, with no Unreleased entry, with a tag that
/// exists, or with a version code that is not higher than the project version code.
/// </summary>
internal static class ReleasePrepare
{
    /// <summary>Reads the bump input of the release workflow.</summary>
    /// <param name="text">auto, patch, minor or major.</param>
    /// <returns>The bump.</returns>
    /// <exception cref="ArgumentException">The text is not a known bump.</exception>
    public static VersionBump ParseBump(string text)
    {
        return text switch
        {
            "auto" => VersionBump.Auto,
            "patch" => VersionBump.Patch,
            "minor" => VersionBump.Minor,
            "major" => VersionBump.Major,
            _ => throw new ArgumentException("The bump must be auto, patch, minor or major.", nameof(text)),
        };
    }

    /// <summary>Returns the highest version of the strict vX.Y.Z tags.</summary>
    /// <param name="tags">The tag names.</param>
    /// <returns>The highest version, or null when there is no release tag.</returns>
    public static AppVersion? LatestRelease(IEnumerable<string> tags)
    {
        return AppVersion.ReleaseTags(tags).MaxBy(static version => version.VersionCode);
    }

    /// <summary>
    /// Returns the next version. Auto raises the major part for a breaking change, the minor part for a feat, and the patch
    /// part for each other commit. While the major part is 0, a breaking change raises only the minor part, as in Folium.
    /// </summary>
    /// <param name="current">The version of the previous release.</param>
    /// <param name="commits">The commits since the previous release.</param>
    /// <param name="bump">The requested bump.</param>
    /// <returns>The next version, or null when it is outside the limits of the version code.</returns>
    public static AppVersion? NextVersion(AppVersion current, IReadOnlyList<ReleaseCommit> commits, VersionBump bump)
    {
        ArgumentNullException.ThrowIfNull(current);
        ArgumentNullException.ThrowIfNull(commits);
        VersionBump resolved = bump == VersionBump.Auto
            ? commits.Select(commit => Classify(current, commit)).DefaultIfEmpty(VersionBump.Patch).Max()
            : bump;
        return current.Bump(resolved);
    }

    /// <summary>Prepares the release.</summary>
    /// <param name="request">The inputs.</param>
    /// <returns>The prepared release, or the problem.</returns>
    public static PreparePlan Run(PrepareRequest request)
    {
        ArgumentNullException.ThrowIfNull(request);
        AndroidVersion? source = AndroidVersionSource.Read(request.Csproj);
        AppVersion? projectVersion = AppVersion.Parse(source?.DisplayVersion);
        if (source is null || projectVersion is null)
        {
            return Refused(ReleaseProblem.VersionSourceInvalid);
        }

        AppVersion? latest = LatestRelease(request.MergedTags);
        string? notes = ChangelogUpdate.ReadUnreleased(request.Changelog);
        AppVersion? next = NextVersion(latest ?? projectVersion, request.Commits, request.Bump);
        ReleaseProblem problem = (notes, next) switch
        {
            _ when request.Commits.Count == 0 => ReleaseProblem.NothingToRelease,
            (null, _) => ReleaseProblem.ChangelogInvalid,
            ({ Length: 0 }, _) => ReleaseProblem.NoUnreleasedNotes,
            (_, null) => ReleaseProblem.InvalidVersion,
            _ when request.AllTags.Contains("v" + next, StringComparer.Ordinal) => ReleaseProblem.TagExists,
            _ when next.VersionCode <= source.VersionCode => ReleaseProblem.VersionCodeNotHigher,
            _ => ReleaseProblem.None,
        };
        if (problem != ReleaseProblem.None)
        {
            return Refused(problem);
        }

        PreparedRelease release = new(
            next!,
            next!.VersionCode,
            latest is null ? null : "v" + latest,
            notes!,
            AndroidVersionSource.Write(request.Csproj, next),
            ChangelogUpdate.Apply(request.Changelog, next, notes!));
        return new PreparePlan(release, ReleaseProblem.None);
    }

    private static VersionBump Classify(AppVersion current, ReleaseCommit commit)
    {
        return ConventionalCommit.IsBreaking(commit)
            ? Breaking(current)
            : Feature(commit);
    }

    private static VersionBump Feature(ReleaseCommit commit)
    {
        return string.Equals(ConventionalCommit.Type(commit.Title), "feat", StringComparison.Ordinal) ? VersionBump.Minor : VersionBump.Patch;
    }

    private static VersionBump Breaking(AppVersion current)
    {
        return current.Major == 0 ? VersionBump.Minor : VersionBump.Major;
    }

    private static PreparePlan Refused(ReleaseProblem problem)
    {
        return new PreparePlan(Release: null, problem);
    }
}

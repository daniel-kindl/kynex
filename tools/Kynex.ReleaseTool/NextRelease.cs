using System;
using Kynex.Core.Updates;

namespace Kynex.ReleaseTool;

/// <summary>
/// Checks that a new release comes after the newest published stable release, and gives the sequence of its manifest.
/// The updater refuses a release that is not newer, and a manifest with a sequence that is not higher.
/// </summary>
internal static class NextRelease
{
    /// <summary>The highest version code that the updater accepts.</summary>
    private const long MAXIMUM_VERSION_CODE = 2_100_000_000;

    /// <summary>Checks the version and the version code of a new release against the last release.</summary>
    /// <param name="version">The new version, with no "v".</param>
    /// <param name="versionCode">The new Android version code.</param>
    /// <param name="previous">The signed manifest of the newest published stable release, or null for the first release.</param>
    /// <param name="trust">The pins.</param>
    /// <param name="verifier">The signature verifier.</param>
    /// <returns>The sequence of the new manifest, or the problem.</returns>
    public static NextPlan Plan(string version, long versionCode, PreviousRelease? previous, UpdateTrust trust, IMetadataSignatureVerifier verifier)
    {
        ArgumentNullException.ThrowIfNull(trust);
        ArgumentNullException.ThrowIfNull(verifier);
        ReleaseVersion? next = ReleaseVersion.Parse(version);
        if (next is null || versionCode is < 1 or > MAXIMUM_VERSION_CODE)
        {
            return Refused(ReleaseProblem.InvalidVersion);
        }

        if (previous is null)
        {
            return new NextPlan(1, ReleaseProblem.None);
        }

        UpdateManifest? last = UpdateManifest.Read(previous.Manifest, previous.Signature, trust, verifier).Value;
        return last switch
        {
            null => Refused(ReleaseProblem.PreviousManifestInvalid),
            _ when next <= last.Version => Refused(ReleaseProblem.VersionNotHigher),
            _ when versionCode <= last.VersionCode => Refused(ReleaseProblem.VersionCodeNotHigher),
            _ => new NextPlan(last.Sequence + 1, ReleaseProblem.None),
        };
    }

    private static NextPlan Refused(ReleaseProblem problem)
    {
        return new NextPlan(0, problem);
    }
}

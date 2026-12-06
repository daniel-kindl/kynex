using System;
using System.Collections.Generic;

namespace Kynex.Core.Updates;

/// <summary>
/// A release as the release source lists it, in a portable form with no GitHub API type. Kynex trusts none of it until
/// the signed metadata confirms it (invariant 13).
/// </summary>
/// <param name="ApiUri">The API URL of the release. It shows the repository.</param>
/// <param name="Tag">The release tag.</param>
/// <param name="IsDraft">True for a draft.</param>
/// <param name="IsPrerelease">True for a pre-release.</param>
/// <param name="Assets">The assets of the release.</param>
public sealed record PublishedRelease(Uri ApiUri, string Tag, bool IsDraft, bool IsPrerelease, IReadOnlyList<ReleaseAsset> Assets)
{
    /// <summary>Gets the release notes as GitHub gives them, or an empty string. They are not signed.</summary>
    public string Notes { get; init; } = string.Empty;
}

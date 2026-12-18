using System.Collections.Generic;

namespace Kynex.Core.Updates;

/// <summary>The latest release of the repository, as GitHub reports it.</summary>
/// <param name="Tag">The tag, for example "v1.2.3".</param>
/// <param name="IsDraft">Whether the release is a draft.</param>
/// <param name="IsPrerelease">Whether the release is a pre-release.</param>
/// <param name="Assets">The uploaded files of the release.</param>
public sealed record PublishedRelease(string Tag, bool IsDraft, bool IsPrerelease, IReadOnlyList<ReleaseAsset> Assets);

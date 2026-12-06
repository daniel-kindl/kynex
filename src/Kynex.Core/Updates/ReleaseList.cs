using System.Collections.Generic;

namespace Kynex.Core.Updates;

/// <summary>The published releases and the cache for the next conditional request.</summary>
/// <param name="Releases">The releases, in response order.</param>
/// <param name="Cache">The cache to store, or null when the response cannot be cached.</param>
public sealed record ReleaseList(IReadOnlyList<PublishedRelease> Releases, ReleaseListCache? Cache);

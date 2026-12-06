using System.Collections.Generic;

namespace Kynex.Core.Updates;

/// <summary>The stable releases that can be candidates, highest version first, and the releases that Kynex ignores.</summary>
/// <param name="Candidates">The candidates, highest version first.</param>
/// <param name="Rejected">The ignored releases with their reasons, in response order.</param>
public sealed record ReleaseCatalogResult(IReadOnlyList<StableRelease> Candidates, IReadOnlyList<RejectedRelease> Rejected);

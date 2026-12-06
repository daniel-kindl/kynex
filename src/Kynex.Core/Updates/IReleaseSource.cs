using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>
/// Reads the public release data of the canonical repository (UPD-001 steps 1 and 2). An adapter implements it with
/// unauthenticated HTTPS requests to the official GitHub endpoints. Each method reports a network, HTTP or format
/// failure as a failed result and does not throw for it. Only a cancellation throws.
/// </summary>
public interface IReleaseSource
{
    /// <summary>Lists the published releases.</summary>
    /// <param name="cached">The list from the last successful read, for a conditional request, or null.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>
    /// The releases. On "not modified" the value has the releases of the cached list. The adapter owns the format of the
    /// cache, and Kynex stores it as it is.
    /// </returns>
    Task<SourceResult<ReleaseList>> ListReleasesAsync(ReleaseListCache? cached, CancellationToken cancellationToken);

    /// <summary>Reads the live revocation ledger file from the default branch.</summary>
    /// <param name="entityTag">The entity tag of the stored live ledger, for a conditional request, or null.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The envelope bytes, "not modified", "not found" or a failure.</returns>
    Task<SourceResult<byte[]>> GetLiveLedgerAsync(string? entityTag, CancellationToken cancellationToken);

    /// <summary>Downloads a small release asset, such as the manifest, its signature or the ledger.</summary>
    /// <param name="asset">The asset.</param>
    /// <param name="maxBytes">The largest accepted size.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The bytes, "not found" or a failure.</returns>
    Task<SourceResult<byte[]>> GetAssetAsync(ReleaseAsset asset, int maxBytes, CancellationToken cancellationToken);
}

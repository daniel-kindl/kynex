using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>Reads the latest release of the repository.</summary>
public interface IReleaseFeed
{
    /// <summary>Reads the latest stable release.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The release, or null when the repository has no release.</returns>
    /// <exception cref="UpdateSourceException">GitHub could not be reached, or its answer could not be read.</exception>
    Task<PublishedRelease?> GetLatestAsync(CancellationToken cancellationToken);
}

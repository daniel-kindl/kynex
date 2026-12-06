using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>The durable store of the updater state.</summary>
public interface IUpdateStateStore
{
    /// <summary>Reads the state.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The state, or <see cref="UpdateState.Empty"/> before the first save.</returns>
    /// <exception cref="UpdateStateException">The store could not read.</exception>
    Task<UpdateState> LoadAsync(CancellationToken cancellationToken);

    /// <summary>Writes the state durably.</summary>
    /// <param name="state">The state.</param>
    /// <param name="cancellationToken">Cancels the write before it starts.</param>
    /// <returns>A task that completes after the commit.</returns>
    /// <exception cref="UpdateStateException">The store could not write, or the state lowers a trusted sequence.</exception>
    Task SaveAsync(UpdateState state, CancellationToken cancellationToken);
}

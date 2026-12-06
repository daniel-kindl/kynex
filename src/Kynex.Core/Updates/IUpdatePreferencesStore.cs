using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>The durable store of the update preferences.</summary>
public interface IUpdatePreferencesStore
{
    /// <summary>Reads the preferences.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The preferences, or <see cref="UpdatePreferences.Default"/> before the first save.</returns>
    /// <exception cref="UpdateStateException">The store could not read.</exception>
    Task<UpdatePreferences> LoadAsync(CancellationToken cancellationToken);

    /// <summary>Writes the preferences durably.</summary>
    /// <param name="preferences">The preferences.</param>
    /// <param name="cancellationToken">Cancels the write before it starts.</param>
    /// <returns>A task that completes after the write.</returns>
    /// <exception cref="UpdateStateException">The store could not write.</exception>
    Task SaveAsync(UpdatePreferences preferences, CancellationToken cancellationToken);
}

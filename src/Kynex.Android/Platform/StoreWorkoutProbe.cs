using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Storage;

namespace Kynex.Android.Platform;

/// <summary>
/// Tells the updater whether the store has an active or paused workout (R-049). The store opens at the first check. When
/// the store does not open or cannot read, the probe reports an open workout, so the installation never starts on a
/// guess.
/// </summary>
/// <param name="sessions">Gives the workout store.</param>
internal sealed class StoreWorkoutProbe(Func<IWorkoutSessionRepository> sessions) : IOpenWorkoutProbe
{
    /// <inheritdoc/>
    public async Task<bool> HasOpenWorkoutAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await sessions().FindOpenAsync(cancellationToken).ConfigureAwait(false) is not null;
        }
        catch (Exception exception) when (exception is StoreMigrationException or WorkoutStoreException)
        {
            return true;
        }
    }
}

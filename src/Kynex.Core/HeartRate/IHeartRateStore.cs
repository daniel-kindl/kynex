using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.Core.HeartRate;

/// <summary>The durable heart rate ledger and the preferred sensor. Each call is one committed transaction.</summary>
public interface IHeartRateStore
{
    /// <summary>Adds an entry at the end of the ledger of a session.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="entry">The entry.</param>
    /// <param name="cancellationToken">Cancels the write before it starts.</param>
    /// <returns>A task that completes after the commit.</returns>
    /// <exception cref="WorkoutStoreException">The store could not write.</exception>
    Task AppendAsync(Guid sessionId, HeartRateEntry entry, CancellationToken cancellationToken);

    /// <summary>Reads the ledger of a session in the order of receipt.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The entries, or an empty list when the session has none.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    Task<IReadOnlyList<HeartRateEntry>> ReadAsync(Guid sessionId, CancellationToken cancellationToken);

    /// <summary>Reads the last entry of the ledger of a session.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The last entry, or null when the ledger is empty.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    Task<HeartRateEntry?> FindLastAsync(Guid sessionId, CancellationToken cancellationToken);

    /// <summary>Reads the preferred sensor.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The sensor, or null when the user has not selected one.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    Task<HeartRateSensor?> FindPreferredAsync(CancellationToken cancellationToken);

    /// <summary>Saves the preferred sensor.</summary>
    /// <param name="sensor">The sensor.</param>
    /// <param name="cancellationToken">Cancels the write before it starts.</param>
    /// <returns>A task that completes after the commit.</returns>
    /// <exception cref="WorkoutStoreException">The store could not write.</exception>
    Task SavePreferredAsync(HeartRateSensor sensor, CancellationToken cancellationToken);

    /// <summary>Forgets the preferred sensor.</summary>
    /// <param name="cancellationToken">Cancels the write before it starts.</param>
    /// <returns>A task that completes after the commit.</returns>
    /// <exception cref="WorkoutStoreException">The store could not write.</exception>
    Task ForgetPreferredAsync(CancellationToken cancellationToken);
}

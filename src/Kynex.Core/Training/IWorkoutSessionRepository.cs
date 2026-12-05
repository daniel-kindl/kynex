using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Training;

/// <summary>The durable local store of workout sessions.</summary>
public interface IWorkoutSessionRepository
{
    /// <summary>
    /// Runs work in one transaction. Only one update runs at a time. The task completes only after the
    /// store committed the transaction durably. When the work or the commit fails, the store keeps
    /// nothing of the update.
    /// </summary>
    /// <typeparam name="TResult">The result type of the work.</typeparam>
    /// <param name="operation">A short, stable name of the operation, for failure reports.</param>
    /// <param name="work">The work. It must not wait for other updates.</param>
    /// <param name="cancellationToken">Cancels the update before it starts.</param>
    /// <returns>The result of the work.</returns>
    /// <exception cref="WorkoutStoreException">The store could not complete the update.</exception>
    Task<TResult> UpdateAsync<TResult>(string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken);

    /// <summary>
    /// Runs work that only reads, in one read transaction. A read does not wait for the write lock, so a long read
    /// does not hold back an update.
    /// </summary>
    /// <typeparam name="TResult">The result type of the work.</typeparam>
    /// <param name="operation">A short, stable name of the operation, for failure reports.</param>
    /// <param name="work">The work. It must not write.</param>
    /// <param name="cancellationToken">Cancels the read before it starts.</param>
    /// <returns>The result of the work.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    Task<TResult> ReadAsync<TResult>(string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken);

    /// <summary>Reads a session.</summary>
    /// <param name="sessionId">The session identifier.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The session, or null when the store has no such session.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    Task<WorkoutSession?> FindAsync(Guid sessionId, CancellationToken cancellationToken);

    /// <summary>Reads the session that is active or paused.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The open session, or null when no session is open.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    Task<WorkoutSession?> FindOpenAsync(CancellationToken cancellationToken);

    /// <summary>Reads a routine in a read transaction.</summary>
    /// <param name="routineId">The routine identifier.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The routine, or null when the store has no such routine.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    Task<Routine?> FindRoutineAsync(Guid routineId, CancellationToken cancellationToken);
}

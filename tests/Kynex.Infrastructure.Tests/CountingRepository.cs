using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.Infrastructure.Tests;

/// <summary>Counts the write transactions and the read transactions that commands start on a repository.</summary>
/// <param name="inner">The repository that does the work.</param>
internal sealed class CountingRepository(IWorkoutSessionRepository inner) : IWorkoutSessionRepository
{
    public int Updates { get; private set; }

    public int Reads { get; private set; }

    /// <summary>Gets or sets a value indicating whether each write transaction fails, as a full disk makes it fail.</summary>
    public bool FailsUpdates { get; set; }

    public Task<TResult> UpdateAsync<TResult>(string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken)
    {
        Updates++;
        return FailsUpdates
            ? Task.FromException<TResult>(new WorkoutStoreException("A test made the write fail."))
            : inner.UpdateAsync(operation, work, cancellationToken);
    }

    public Task<TResult> ReadAsync<TResult>(string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken)
    {
        Reads++;
        return inner.ReadAsync(operation, work, cancellationToken);
    }

    public Task<WorkoutSession?> FindAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return inner.FindAsync(sessionId, cancellationToken);
    }

    public Task<WorkoutSession?> FindOpenAsync(CancellationToken cancellationToken)
    {
        return inner.FindOpenAsync(cancellationToken);
    }

    public Task<Routine?> FindRoutineAsync(Guid routineId, CancellationToken cancellationToken)
    {
        return inner.FindRoutineAsync(routineId, cancellationToken);
    }
}

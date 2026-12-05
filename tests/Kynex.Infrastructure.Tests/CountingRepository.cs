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

    public Task<TResult> UpdateAsync<TResult>(string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken)
    {
        Updates++;
        return inner.UpdateAsync(operation, work, cancellationToken);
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

using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.App.Tests.Support;

/// <summary>Passes each call to the store. When the test sets <see cref="FailUpdates"/>, each update fails as a broken store does.</summary>
/// <param name="inner">The real store.</param>
internal sealed class FailingSessionRepository(IWorkoutSessionRepository inner) : IWorkoutSessionRepository
{
    public bool FailUpdates { get; set; }

    public Task<TResult> UpdateAsync<TResult>(string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken)
    {
        return FailUpdates
            ? Task.FromException<TResult>(new WorkoutStoreException("The test store failed."))
            : inner.UpdateAsync(operation, work, cancellationToken);
    }

    public Task<TResult> ReadAsync<TResult>(string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken)
    {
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

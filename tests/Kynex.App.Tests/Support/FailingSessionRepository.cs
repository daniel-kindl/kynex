using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.App.Tests.Support;

/// <summary>
/// Passes each call to the store and keeps the name of each read. When the test sets <see cref="FailUpdates"/>, each
/// update fails as a broken store does. A test can hold each update with <see cref="UpdateGate"/>, and the update then also fails when <see cref="FailUpdates"/> is set while it waits. A read whose name is in <see cref="FailedReads"/> fails in the same way. The next
/// read whose name is in <see cref="HeldReads"/> ends only after its task, so a test can make reads end out of order.
/// </summary>
/// <param name="inner">The real store.</param>
internal sealed class FailingSessionRepository(IWorkoutSessionRepository inner) : IWorkoutSessionRepository
{
    public bool FailUpdates { get; set; }

    /// <summary>Gets or sets a value indicating whether the read of a whole session fails, as a broken store does.</summary>
    public bool FailFind { get; set; }

    /// <summary>Gets or sets a task that each update waits for before the store commits it. Null means no wait.</summary>
    public Task? UpdateGate { get; set; }

    public ISet<string> FailedReads { get; } = new HashSet<string>(StringComparer.Ordinal);

    public List<string> Reads { get; } = [];

    public Dictionary<string, Task> HeldReads { get; } = [with(StringComparer.Ordinal)];

    public Task<TResult> UpdateAsync<TResult>(string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken)
    {
        return FailUpdates
            ? Task.FromException<TResult>(new WorkoutStoreException("The test store failed."))
            : UpdateAfterGateAsync(operation, work, cancellationToken);
    }

    private async Task<TResult> UpdateAfterGateAsync<TResult>(string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken)
    {
        if (UpdateGate is { } gate)
        {
            await gate.ConfigureAwait(false);

            // A store can fail after a write started, so a test can set the failure while the write waits.
            if (FailUpdates)
            {
                throw new WorkoutStoreException("The test store failed.");
            }
        }

        return await inner.UpdateAsync(operation, work, cancellationToken).ConfigureAwait(false);
    }

    public Task<TResult> ReadAsync<TResult>(string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken)
    {
        Reads.Add(operation);
        if (FailedReads.Contains(operation))
        {
            return Task.FromException<TResult>(new WorkoutStoreException("The test store failed."));
        }

        Task<TResult> read = inner.ReadAsync(operation, work, cancellationToken);
        return HeldReads.Remove(operation, out Task? hold) ? HoldAsync(read, hold) : read;
    }

    private static async Task<TResult> HoldAsync<TResult>(Task<TResult> read, Task hold)
    {
        TResult result = await read.ConfigureAwait(false);
        await hold.ConfigureAwait(false);
        return result;
    }

    public Task<WorkoutSession?> FindAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return FailFind
            ? Task.FromException<WorkoutSession?>(new WorkoutStoreException("The test store failed."))
            : inner.FindAsync(sessionId, cancellationToken);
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

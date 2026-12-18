using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.App.Tests.Support;

/// <summary>
/// Passes each call to the store and keeps the name of each read. When the test sets <see cref="FailUpdates"/>, each
/// update fails as a broken store does. A read whose name is in <see cref="FailedReads"/> fails in the same way. The next
/// read whose name is in <see cref="HeldReads"/> ends only after its task, so a test can make reads end out of order.
/// </summary>
/// <param name="inner">The real store.</param>
internal sealed class FailingSessionRepository(IWorkoutSessionRepository inner) : IWorkoutSessionRepository
{
    public bool FailUpdates { get; set; }

    /// <summary>Gets or sets a value indicating whether a read of one session by its identifier fails.</summary>
    public bool FailFinds { get; set; }

    /// <summary>
    /// Gets or sets a task that the next update waits for, or null. After the wait, the update fails when
    /// <see cref="FailUpdates"/> is set at that moment.
    /// </summary>
    public Task? HeldUpdate { get; set; }

    /// <summary>Gets or sets a task that the next read of one session by its identifier waits for, or null.</summary>
    public Task? HeldFind { get; set; }

    public ISet<string> FailedReads { get; } = new HashSet<string>(StringComparer.Ordinal);

    public List<string> Reads { get; } = [];

    public Dictionary<string, Task> HeldReads { get; } = [with(StringComparer.Ordinal)];

    public Task<TResult> UpdateAsync<TResult>(string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken)
    {
        if (HeldUpdate is { } hold)
        {
            HeldUpdate = null;
            return UpdateAfterAsync(hold, operation, work, cancellationToken);
        }

        return FailUpdates
            ? Task.FromException<TResult>(new WorkoutStoreException("The test store failed."))
            : inner.UpdateAsync(operation, work, cancellationToken);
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

    private async Task<TResult> UpdateAfterAsync<TResult>(Task hold, string operation, Func<IWorkoutSessionUnit, TResult> work, CancellationToken cancellationToken)
    {
        await hold.ConfigureAwait(false);
        return FailUpdates
            ? throw new WorkoutStoreException("The test store failed.")
            : await inner.UpdateAsync(operation, work, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<TResult> HoldAsync<TResult>(Task<TResult> read, Task hold)
    {
        TResult result = await read.ConfigureAwait(false);
        await hold.ConfigureAwait(false);
        return result;
    }

    public Task<WorkoutSession?> FindAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        if (HeldFind is { } hold)
        {
            HeldFind = null;
            return HoldAsync(inner.FindAsync(sessionId, cancellationToken), hold);
        }

        return FailFinds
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

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Training;

namespace Kynex.Core.HeartRate;

/// <summary>The heart rate ledger and the preferred sensor in the workout store.</summary>
/// <param name="repository">The workout store.</param>
public sealed class HeartRateStore(IWorkoutSessionRepository repository) : IHeartRateStore
{
    private const string APPEND = "append-heart-rate";
    private const string READ = "read-heart-rate";
    private const string FIND_LAST = "find-last-heart-rate";
    private const string FIND_PREFERRED = "find-preferred-sensor";
    private const string SAVE_PREFERRED = "save-preferred-sensor";
    private const string FORGET_PREFERRED = "forget-preferred-sensor";

    private readonly IWorkoutSessionRepository _repository = repository ?? throw new ArgumentNullException(nameof(repository));

    /// <inheritdoc/>
    public Task AppendAsync(Guid sessionId, HeartRateEntry entry, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(entry);
        return _repository.UpdateAsync(APPEND, unit => { unit.AppendHeartRate(sessionId, entry); return true; }, cancellationToken);
    }

    /// <summary>Reads the ledger of a session in the order of receipt.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The entries.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<IReadOnlyList<HeartRateEntry>> ReadAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return _repository.ReadAsync(READ, unit => unit.ReadHeartRate(sessionId), cancellationToken);
    }

    /// <inheritdoc/>
    public Task<HeartRateEntry?> FindLastAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return _repository.ReadAsync(FIND_LAST, unit => unit.ReadHeartRate(sessionId) is { Count: > 0 } ledger ? ledger[^1] : null, cancellationToken);
    }

    /// <inheritdoc/>
    public Task<HeartRateSensor?> FindPreferredAsync(CancellationToken cancellationToken)
    {
        return _repository.ReadAsync(FIND_PREFERRED, static unit => unit.FindPreferredSensor(), cancellationToken);
    }

    /// <inheritdoc/>
    public Task SavePreferredAsync(HeartRateSensor sensor, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(sensor);
        return _repository.UpdateAsync(SAVE_PREFERRED, unit => { unit.SavePreferredSensor(sensor); return true; }, cancellationToken);
    }

    /// <inheritdoc/>
    public Task ForgetPreferredAsync(CancellationToken cancellationToken)
    {
        return _repository.UpdateAsync(FORGET_PREFERRED, static unit => { unit.ForgetPreferredSensor(); return true; }, cancellationToken);
    }
}

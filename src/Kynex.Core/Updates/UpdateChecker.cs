using System;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>
/// Checks for a stable release (UPD-001 steps 1 to 4, R-044). A scheduled check runs at most once per day. A manual check
/// skips the cooldown and the backoff, but waits for a GitHub rate limit. A failure never throws: it returns the cached
/// status and schedules a retry with exponential backoff. A store failure offers no release, because Kynex cannot keep
/// its trusted sequences. The check never starts a download (AC-045).
/// </summary>
/// <param name="trust">The pinned trust anchor.</param>
/// <param name="source">The release source.</param>
/// <param name="store">The update state store.</param>
/// <param name="verifier">The signature verifier.</param>
/// <param name="time">The clock.</param>
/// <param name="listener">The receiver of the diagnostic events.</param>
/// <param name="jitter">A source of numbers from 0 to 1 for the backoff jitter, or null for a random source.</param>
public sealed class UpdateChecker(
    UpdateTrust trust,
    IReleaseSource source,
    IUpdateStateStore store,
    IMetadataSignatureVerifier verifier,
    TimeProvider time,
    IUpdateCheckListener listener,
    Func<double>? jitter = null) : IDisposable
{
    private const int JITTER_STEPS = 1000;

    private readonly UpdateTrust _trust = trust ?? throw new ArgumentNullException(nameof(trust));
    private readonly IUpdateStateStore _store = store ?? throw new ArgumentNullException(nameof(store));
    private readonly IMetadataSignatureVerifier _verifier = verifier ?? throw new ArgumentNullException(nameof(verifier));
    private readonly TimeProvider _time = time ?? throw new ArgumentNullException(nameof(time));
    private readonly IUpdateCheckListener _listener = listener ?? throw new ArgumentNullException(nameof(listener));
    private readonly Func<double> _jitter = jitter ?? (() => RandomNumberGenerator.GetInt32(JITTER_STEPS) / (double)JITTER_STEPS);
    private readonly ReleaseDiscovery _discovery = new(trust, source ?? throw new ArgumentNullException(nameof(source)), verifier, listener);
    private readonly SemaphoreSlim _gate = new(1, 1);

    /// <summary>Runs one check. Only one check runs at a time.</summary>
    /// <param name="trigger">What started the check.</param>
    /// <param name="installed">The installed app and the device.</param>
    /// <param name="cancellationToken">Cancels the check.</param>
    /// <returns>The status.</returns>
    public async Task<UpdateStatus> CheckAsync(UpdateCheckTrigger trigger, InstalledRelease installed, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(installed);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            UpdateStatus status = await RunAsync(trigger, installed, cancellationToken).ConfigureAwait(false);
            _listener.OnCheckFinished(trigger, status);
            return status;
        }
        finally
        {
            _ = _gate.Release();
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _gate.Dispose();
    }

    private async Task<UpdateStatus> RunAsync(UpdateCheckTrigger trigger, InstalledRelease installed, CancellationToken cancellationToken)
    {
        if (!_trust.IsConfigured)
        {
            return new UpdateStatus { Outcome = UpdateCheckOutcome.NotConfigured };
        }

        UpdateState state;
        try
        {
            state = await _store.LoadAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (UpdateStateException exception)
        {
            _listener.OnStoreFailed("load", exception);
            return new UpdateStatus { Outcome = UpdateCheckOutcome.StoreFailed };
        }

        DateTimeOffset now = _time.GetUtcNow();
        return state switch
        {
            _ when UpdateSchedule.IsRateLimited(state, now) => Cached(state, installed, now, UpdateCheckOutcome.RateLimited, RetryCategory.RateLimited),
            _ when trigger == UpdateCheckTrigger.Scheduled && !UpdateSchedule.IsDue(state, now) => Cached(state, installed, now, UpdateCheckOutcome.NotDue, RetryCategory.None),
            _ => await CheckOnlineAsync(state, installed, now, cancellationToken).ConfigureAwait(false),
        };
    }

    private async Task<UpdateStatus> CheckOnlineAsync(UpdateState state, InstalledRelease installed, DateTimeOffset now, CancellationToken cancellationToken)
    {
        Discovery discovery = await _discovery.DiscoverAsync(state, installed, now, cancellationToken).ConfigureAwait(false);
        UpdateState next;
        UpdateStatus status;
        if (discovery.Next is null || discovery.Status is null)
        {
            next = UpdateSchedule.Failed(state, now, discovery.Failure, discovery.RetryAfter, _jitter());
            status = Cached(next, installed, now, UpdateCheckOutcome.Failed, discovery.Failure);
        }
        else
        {
            next = UpdateSchedule.Completed(discovery.Next, now);
            status = discovery.Status with { NextScheduledCheck = UpdateSchedule.NextScheduledCheck(next, now) };
        }

        try
        {
            await _store.SaveAsync(next, cancellationToken).ConfigureAwait(false);
            return status;
        }
        catch (UpdateStateException exception)
        {
            _listener.OnStoreFailed("save", exception);
            return new UpdateStatus { Outcome = UpdateCheckOutcome.StoreFailed, Failure = status.Failure };
        }
    }

    private UpdateStatus Cached(UpdateState state, InstalledRelease installed, DateTimeOffset now, UpdateCheckOutcome outcome, RetryCategory failure)
    {
        return CachedStatus.Build(state, installed, now, outcome, failure, _trust, _verifier);
    }
}

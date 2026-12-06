using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.HealthSync;

/// <summary>
/// Imports the exercise sessions of other apps as read-only projections (R-032, HC-001). The first import gets a change
/// token, then reads the sessions of the read window. A later import reads the changes after the stored token. A
/// deletion in the change log removes a projection. An expired token starts one full read of the read window, and the
/// history becomes limited. A full read that reads each page removes each projection of its window that it no longer
/// returns, because the other app deleted that session while the token was expired. A failed read, a missing permission
/// or a full read that stops before its last page never removes a projection, and a projection before the read window
/// stays. The import skips each record of Kynex. It only reads, so it never writes or deletes a record of another app.
/// </summary>
/// <param name="platform">The Health Connect port.</param>
/// <param name="store">The durable sync state.</param>
/// <param name="clock">The clock.</param>
/// <param name="listener">Receives the failed reads and the resyncs.</param>
internal sealed class HealthImporter(IHealthRecordSync platform, IHealthSyncStore store, TimeProvider clock, IHealthSyncListener listener)
{
    /// <summary>The read window of Health Connect with no history permission.</summary>
    private static readonly TimeSpan s_readWindow = TimeSpan.FromDays(30);

    private int _failures;
    private DateTimeOffset? _nextAttemptAt;

    /// <summary>Runs one import.</summary>
    /// <param name="granted">The granted permissions.</param>
    /// <param name="owned">The workouts in the ownership mapping. Their records are Kynex records.</param>
    /// <param name="force">True to read also before the next attempt time.</param>
    /// <param name="cancellationToken">Cancels the import.</param>
    /// <returns>The outcome.</returns>
    /// <exception cref="Training.WorkoutStoreException">The store failed. The import committed each step before the failure.</exception>
    public async Task<HealthImportOutcome> ImportAsync(HealthPermissions granted, IReadOnlySet<Guid> owned, bool force, CancellationToken cancellationToken)
    {
        HealthImportSnapshot snapshot = await store.ReadImportAsync(cancellationToken).ConfigureAwait(false);
        HealthImportOutcome outcome = new(snapshot.HistoryLimited);
        if (!granted.HasFlag(HealthPermissions.ExerciseRead))
        {
            return outcome.Blocked(snapshot.Projections > 0);
        }

        if (!force && _nextAttemptAt > clock.GetUtcNow())
        {
            return outcome.Waiting(_nextAttemptAt.Value);
        }

        HealthImportPass pass = new(owned, platform.OwnPackage, outcome);
        HealthFailure failure = snapshot.ChangeToken is null
            ? await FullReadAsync(pass, limited: snapshot.HistoryLimited, cancellationToken).ConfigureAwait(false)
            : await ReadChangesAsync(pass, snapshot.ChangeToken, cancellationToken).ConfigureAwait(false);
        if (failure == HealthFailure.None)
        {
            _failures = 0;
            _nextAttemptAt = null;
            return outcome.Done();
        }

        if (failure == HealthFailure.PermissionDenied)
        {
            return outcome.Blocked(snapshot.Projections + outcome.Imported > 0);
        }

        _failures++;
        TimeSpan delay = HealthRetry.Delay(_failures);
        _nextAttemptAt = clock.GetUtcNow() + delay;
        listener.OnImportFailed(_failures, failure, delay);
        return outcome.Waiting(_nextAttemptAt.Value);
    }

    private async Task<HealthFailure> ReadChangesAsync(HealthImportPass pass, string token, CancellationToken cancellationToken)
    {
        string current = token;
        while (true)
        {
            HealthChangesPage page = await platform.ReadChangesAsync(current, cancellationToken).ConfigureAwait(false);
            if (page.Failure == HealthFailure.TokenExpired)
            {
                listener.OnResync();
                return await FullReadAsync(pass, limited: true, cancellationToken).ConfigureAwait(false);
            }

            if (page.Failure != HealthFailure.None || page.NextToken is null)
            {
                return page.Failure == HealthFailure.None ? HealthFailure.Transient : page.Failure;
            }

            await pass.CommitAsync(store, page.Upserted, page.DeletedRecordIds, page.NextToken, fullReadWindow: null, cancellationToken).ConfigureAwait(false);
            if (!page.HasMore)
            {
                return HealthFailure.None;
            }

            current = page.NextToken;
        }
    }

    /// <summary>
    /// Gets a change token, then reads each session of the read window, and commits both in one transaction. A change
    /// during the read comes again in the next change read, and the projection of the same identity takes it. The commit
    /// removes each projection that starts in the read window and that the read did not return. A session that starts in
    /// the window is in the read, because the read takes each session that ends after the start of the window.
    /// </summary>
    /// <param name="pass">The import.</param>
    /// <param name="limited">True when the full read replaces an expired token.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The failure, or none.</returns>
    private async Task<HealthFailure> FullReadAsync(HealthImportPass pass, bool limited, CancellationToken cancellationToken)
    {
        HealthChangeToken token = await platform.GetChangeTokenAsync(cancellationToken).ConfigureAwait(false);
        if (token.Failure != HealthFailure.None || token.Token is null)
        {
            return token.Failure == HealthFailure.None ? HealthFailure.Transient : token.Failure;
        }

        DateTimeOffset now = clock.GetUtcNow();
        DateTimeOffset from = now - s_readWindow;
        List<ExternalExerciseSession> sessions = [];
        string? pageToken = null;
        do
        {
            HealthSessionsPage page = await platform.ReadSessionsAsync(from, pageToken, cancellationToken).ConfigureAwait(false);
            if (page.Failure != HealthFailure.None)
            {
                return page.Failure;
            }

            sessions.AddRange(page.Sessions);
            pageToken = page.NextPageToken;
        }
        while (pageToken is not null);

        pass.Outcome.HistoryLimited |= limited;
        await pass.CommitAsync(store, sessions, [], token.Token, new HealthInterval(from, now), cancellationToken).ConfigureAwait(false);
        return HealthFailure.None;
    }

    /// <summary>One import with the records that it skips.</summary>
    /// <param name="owned">The workouts in the ownership mapping.</param>
    /// <param name="ownPackage">The package of Kynex.</param>
    /// <param name="outcome">The outcome that the import counts in.</param>
    private sealed class HealthImportPass(IReadOnlySet<Guid> owned, string ownPackage, HealthImportOutcome outcome)
    {
        public HealthImportOutcome Outcome => outcome;

        public async Task CommitAsync(
            IHealthSyncStore store,
            IReadOnlyList<ExternalExerciseSession> sessions,
            IReadOnlyList<string> deleted,
            string token,
            HealthInterval? fullReadWindow,
            CancellationToken cancellationToken)
        {
            ImportedSession[] projections = [.. sessions.Where(IsExternal).Select(static session => session.ToProjection())];
            HealthImportBatch batch = new(projections, deleted, token, outcome.HistoryLimited, fullReadWindow);
            outcome.Removed += await store.ApplyImportAsync(batch, cancellationToken).ConfigureAwait(false);
            outcome.Imported += projections.Length;
        }

        /// <summary>Tells if a record comes from another app: not from the package of Kynex and not in the ownership mapping.</summary>
        /// <param name="session">The record.</param>
        /// <returns>True for a record of another app.</returns>
        private bool IsExternal(ExternalExerciseSession session)
        {
            return !string.Equals(session.OriginPackage, ownPackage, StringComparison.Ordinal)
                && !(HealthRecordMapping.TryReadSessionId(session.ClientRecordId, out Guid sessionId) && owned.Contains(sessionId));
        }
    }
}

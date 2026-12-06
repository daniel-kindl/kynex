using System;

namespace Kynex.Core.HealthSync;

/// <summary>
/// An entry of the persisted sync queue (R-033): a Kynex change that Health Connect does not have yet, and its retry
/// state. A confirmed write or delete removes the entry in the same transaction that updates the mapping.
/// </summary>
/// <param name="SessionId">The workout.</param>
/// <param name="Operation">What Health Connect must do.</param>
/// <param name="Revision">The local revision of the change.</param>
/// <param name="Attempts">The failed attempts for this operation and revision.</param>
/// <param name="NextAttemptAt">The earliest time of the next attempt, or null when the entry is due now.</param>
/// <param name="LastFailure">The category of the last failed attempt, or none.</param>
/// <param name="IsTerminal">True when Health Connect refused the request. Only a new revision or a manual retry tries it again.</param>
public sealed record HealthQueueEntry(
    Guid SessionId,
    HealthQueueOperation Operation,
    long Revision,
    int Attempts,
    DateTimeOffset? NextAttemptAt,
    HealthFailure LastFailure,
    bool IsTerminal)
{
    /// <summary>Creates an entry with no attempt.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="operation">What Health Connect must do.</param>
    /// <param name="revision">The local revision of the change.</param>
    /// <returns>The entry.</returns>
    public static HealthQueueEntry New(Guid sessionId, HealthQueueOperation operation, long revision)
    {
        return new HealthQueueEntry(sessionId, operation, revision, Attempts: 0, NextAttemptAt: null, HealthFailure.None, IsTerminal: false);
    }
}

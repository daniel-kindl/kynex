using System;

namespace Kynex.Core.Updates;

/// <summary>The result of a discovery: the new state and status, or the failure.</summary>
/// <param name="Next">The new state without the schedule, or null after a failure.</param>
/// <param name="Status">The status without the next check, or null after a failure.</param>
/// <param name="Failure">Why the discovery failed, or none.</param>
/// <param name="RetryAfter">How long GitHub asked Kynex to wait, or null.</param>
internal sealed record Discovery(UpdateState? Next, UpdateStatus? Status, RetryCategory Failure, TimeSpan? RetryAfter)
{
    /// <summary>Makes a failed discovery.</summary>
    /// <param name="failure">Why it failed. None becomes an invalid response.</param>
    /// <param name="retryAfter">How long GitHub asked Kynex to wait, or null.</param>
    /// <returns>The failed discovery.</returns>
    public static Discovery Failed(RetryCategory failure, TimeSpan? retryAfter)
    {
        return new Discovery(Next: null, Status: null, failure == RetryCategory.None ? RetryCategory.InvalidResponse : failure, retryAfter);
    }
}

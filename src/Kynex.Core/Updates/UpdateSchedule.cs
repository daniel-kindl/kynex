using System;

namespace Kynex.Core.Updates;

/// <summary>
/// The timing rules of the update check (R-044, D-042): at most one scheduled check per day, exponential backoff with
/// jitter after a failure, and a wait until the reset after a GitHub rate limit. No wait is longer than one day.
/// </summary>
internal static class UpdateSchedule
{
    private const double MAX_JITTER = 0.25;
    private const int MAX_DOUBLINGS = 16;

    private static readonly TimeSpan Cooldown = TimeSpan.FromHours(24);
    private static readonly TimeSpan FirstBackoff = TimeSpan.FromMinutes(15);
    private static readonly TimeSpan MinimumRateLimitWait = TimeSpan.FromMinutes(1);

    /// <summary>Returns true when a rate limit still blocks each request.</summary>
    /// <param name="state">The stored state.</param>
    /// <param name="now">The current instant.</param>
    /// <returns>True while the rate limit lasts.</returns>
    public static bool IsRateLimited(UpdateState state, DateTimeOffset now)
    {
        return Valid(state.RateLimitedUntil, now) > now;
    }

    /// <summary>Returns true when a scheduled check can send requests.</summary>
    /// <param name="state">The stored state.</param>
    /// <param name="now">The current instant.</param>
    /// <returns>True after the cooldown and the backoff.</returns>
    public static bool IsDue(UpdateState state, DateTimeOffset now)
    {
        return NextScheduledCheck(state, now) is null;
    }

    /// <summary>Returns the earliest instant of the next scheduled check.</summary>
    /// <param name="state">The stored state.</param>
    /// <param name="now">The current instant.</param>
    /// <returns>The instant, or null when a check is due now.</returns>
    public static DateTimeOffset? NextScheduledCheck(UpdateState state, DateTimeOffset now)
    {
        DateTimeOffset? next = Valid(state.LastCompletedCheck + Cooldown, now);
        foreach (DateTimeOffset? instant in (DateTimeOffset?[])[Valid(state.NextAttemptAt, now), Valid(state.RateLimitedUntil, now)])
        {
            if (next is null || instant > next)
            {
                next = instant;
            }
        }

        return next > now ? next : null;
    }

    /// <summary>
    /// Drops a stored instant more than one cooldown after now. Kynex never schedules one that far, so it comes from a
    /// clock that moved back. It must not block each check for days.
    /// </summary>
    /// <param name="instant">The stored instant, or null.</param>
    /// <param name="now">The current instant.</param>
    /// <returns>The instant, or null when it is too far in the future.</returns>
    private static DateTimeOffset? Valid(DateTimeOffset? instant, DateTimeOffset now)
    {
        return instant > now + Cooldown ? null : instant;
    }

    /// <summary>Returns the state after a completed check.</summary>
    /// <param name="state">The state with the results of the check.</param>
    /// <param name="now">The current instant.</param>
    /// <returns>The state with a reset schedule.</returns>
    public static UpdateState Completed(UpdateState state, DateTimeOffset now)
    {
        return state with { LastCompletedCheck = now, NextAttemptAt = null, RateLimitedUntil = null, FailureCount = 0 };
    }

    /// <summary>Returns the state after a failed check.</summary>
    /// <param name="state">The stored state.</param>
    /// <param name="now">The current instant.</param>
    /// <param name="failure">Why the check failed.</param>
    /// <param name="retryAfter">How long GitHub asked Kynex to wait, or null.</param>
    /// <param name="jitter">A number from 0 to 1.</param>
    /// <returns>The state with the retry schedule.</returns>
    public static UpdateState Failed(UpdateState state, DateTimeOffset now, RetryCategory failure, TimeSpan? retryAfter, double jitter)
    {
        if (failure == RetryCategory.RateLimited)
        {
            TimeSpan wait = TimeSpan.FromTicks(Math.Clamp((retryAfter ?? TimeSpan.Zero).Ticks, MinimumRateLimitWait.Ticks, Cooldown.Ticks));
            return state with { RateLimitedUntil = now + wait };
        }

        int failures = state.FailureCount + 1;
        double minutes = FirstBackoff.TotalMinutes * Math.Pow(2, Math.Min(failures - 1, MAX_DOUBLINGS));
        minutes += minutes * MAX_JITTER * Math.Clamp(jitter, 0, 1);
        TimeSpan delay = TimeSpan.FromMinutes(Math.Min(minutes, Cooldown.TotalMinutes));
        return state with { FailureCount = failures, NextAttemptAt = now + delay };
    }
}

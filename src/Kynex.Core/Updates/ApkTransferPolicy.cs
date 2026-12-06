using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>The APK source and the retry timing of the downloads.</summary>
/// <param name="Source">The APK source.</param>
/// <param name="Jitter">A source of numbers from 0 to 1 for the backoff jitter.</param>
/// <param name="Delay">Waits before a retry.</param>
internal sealed record ApkTransferPolicy(IApkSource Source, Func<double> Jitter, Func<TimeSpan, CancellationToken, Task> Delay)
{
    /// <summary>
    /// Gets the delay before the next attempt: the first delay doubled for each failed attempt, at most the cap, and
    /// shortened by the jitter to half at most. A "Retry-After" that is longer wins.
    /// </summary>
    /// <param name="attempt">The number of the failed attempt, from 1.</param>
    /// <param name="retryAfter">How long the server asked Kynex to wait, or null.</param>
    /// <returns>The delay.</returns>
    public TimeSpan Backoff(int attempt, TimeSpan? retryAfter)
    {
        double factor = Math.Pow(2, attempt - 1);
        TimeSpan exponential = TimeSpan.FromTicks((long)Math.Min(UpdateDownloader.FirstDelay.Ticks * factor, UpdateDownloader.MaxDelay.Ticks));
        TimeSpan jittered = exponential * (0.5 + (0.5 * Math.Clamp(Jitter(), 0, 1)));
        return retryAfter is { } wait && wait > jittered ? wait : jittered;
    }
}

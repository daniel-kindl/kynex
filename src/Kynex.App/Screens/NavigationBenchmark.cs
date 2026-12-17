using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.App.Screens;

/// <summary>
/// The PERF-001 navigation benchmark (AC-039). Each round goes from Train to History, the detail of a workout, back to
/// History, Settings and Train. A trial starts at the request and ends when the screen has its data and the UI
/// settled. A trial that does not end in time, or that does not show the right screen, is a failure.
/// </summary>
internal static class NavigationBenchmark
{
    public static async Task<IReadOnlyList<NavigationTrial>> RunAsync(
        Navigator navigator,
        Guid detailSessionId,
        int rounds,
        Func<Task> settle,
        TimeSpan timeout,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(navigator);
        ArgumentNullException.ThrowIfNull(settle);
        ArgumentOutOfRangeException.ThrowIfNegative(rounds);
        (string Name, Func<Task> Go, Func<bool> Shown)[] steps =
        [
            ("train-history", () => navigator.ShowTabAsync(Tab.History), () => navigator.Current is HistoryViewModel),
            ("history-detail", () => navigator.ShowDetailAsync(detailSessionId), () => navigator.Current is WorkoutDetailViewModel { Overview.Count: > 0 }),
            ("detail-history", navigator.GoBackAsync, () => navigator.Current is HistoryViewModel),
            ("history-settings", () => navigator.ShowTabAsync(Tab.Settings), () => navigator.Current is SettingsViewModel),
            ("settings-train", navigator.ShowTrainAsync, () => navigator.Current is TrainViewModel),
        ];
        List<NavigationTrial> trials = [with(rounds * steps.Length)];
        await navigator.ShowTrainAsync().ConfigureAwait(true);
        for (int round = 0; round < rounds; round++)
        {
            foreach ((string name, Func<Task> go, Func<bool> shown) in steps)
            {
                cancellationToken.ThrowIfCancellationRequested();
                trials.Add(new NavigationTrial(name, await TimeAsync(go, shown, settle, timeout, cancellationToken).ConfigureAwait(true)));
            }
        }

        await navigator.ShowTrainAsync().ConfigureAwait(true);
        return trials;
    }

    private static async Task<TimeSpan?> TimeAsync(Func<Task> go, Func<bool> shown, Func<Task> settle, TimeSpan timeout, CancellationToken cancellationToken)
    {
        long begin = Stopwatch.GetTimestamp();
        try
        {
            await go().WaitAsync(timeout, cancellationToken).ConfigureAwait(true);
            TimeSpan left = timeout - Stopwatch.GetElapsedTime(begin);
            if (left <= TimeSpan.Zero)
            {
                return null;
            }

            await settle().WaitAsync(left, cancellationToken).ConfigureAwait(true);
        }
        catch (TimeoutException)
        {
            return null;
        }

        TimeSpan elapsed = Stopwatch.GetElapsedTime(begin);
        return shown() && elapsed <= timeout ? elapsed : null;
    }
}

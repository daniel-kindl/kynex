using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Android.Platform;
using Kynex.App;
using Kynex.App.Screens;
using Kynex.Core.Training;
using Kynex.Infrastructure.Benchmarks;

namespace Kynex.Android.Smoke;

/// <summary>
/// The PERF-001 modes of the smoke build (AC-039, scripts/perf-001.sh). Each mode runs once per process and writes its
/// samples to logcat (tag KynexPerf): "SAMPLE operation trial milliseconds" or "SAMPLE operation trial FAIL", then
/// "DONE mode" or "ERROR mode type". The smoke build has its own app ID, so the data set never enters a real install.
/// </summary>
internal static class PerfRun
{
    /// <summary>The intent extra that selects a mode.</summary>
    public const string EXTRA = "perf";

    /// <summary>Writes the PERF-001 data set into the empty store of the smoke build.</summary>
    public const string SEED = "seed";

    /// <summary>Times 100 durable set saves.</summary>
    public const string SET_SAVE = "setsave";

    /// <summary>Times 20 rounds of the screen transitions in the shown app.</summary>
    public const string NAVIGATION = "navigation";

    private const int SET_SAVE_TRIALS = 100;
    private const int NAVIGATION_ROUNDS = 20;
    private static int s_started;

    /// <summary>Tells whether a mode runs in place of the app. The navigation mode needs the shown app.</summary>
    /// <param name="mode">The mode.</param>
    /// <returns>True for the seed and the set save modes.</returns>
    public static bool RunsAlone(string? mode)
    {
        return string.Equals(mode, SEED, StringComparison.Ordinal) || string.Equals(mode, SET_SAVE, StringComparison.Ordinal);
    }

    /// <summary>Starts a mode that runs in place of the app.</summary>
    /// <param name="mode">The seed or the set save mode.</param>
    public static void Start(string mode)
    {
        if (Interlocked.Exchange(ref s_started, 1) == 0)
        {
            _ = RunAsync(mode, string.Equals(mode, SEED, StringComparison.Ordinal) ? SeedAsync : SetSaveAsync);
        }
    }

    /// <summary>Starts the navigation mode on the shown app, after Home has its data.</summary>
    /// <param name="app">The shown app.</param>
    public static void StartNavigation(WorkoutApp app)
    {
        if (Interlocked.Exchange(ref s_started, 1) == 0)
        {
            _ = RunAsync(NAVIGATION, () => NavigationAsync(app));
        }
    }

    private static async Task RunAsync(string mode, Func<Task> run)
    {
        try
        {
            await run().ConfigureAwait(false);
            SmokeReport.Perf($"DONE {mode}");
        }
        catch (Exception exception) when (exception is InvalidOperationException or WorkoutStoreException or OperationCanceledException or TimeoutException)
        {
            SmokeReport.Perf($"ERROR {mode} {exception.GetType().Name}");
        }
    }

    private static async Task SeedAsync()
    {
        if (await AppHost.Store.FindAsync(PerfWorkload.SessionId(PerfWorkload.SessionCount - 1), CancellationToken.None).ConfigureAwait(false) is not null)
        {
            SmokeReport.Perf(Line("SEEDED", PerfWorkload.SessionCount));
            return;
        }

        if (await AppHost.Store.ReadAsync("perf seed check", static unit => unit.FindNewestCompleted() is not null, CancellationToken.None).ConfigureAwait(false))
        {
            throw new InvalidOperationException("The store is not empty. Clear the data of the smoke build first.");
        }

        await PerfWorkload.SeedAsync(AppHost.Store, PerfWorkload.SessionCount, DateOnly.FromDateTime(DateTime.UtcNow), CancellationToken.None).ConfigureAwait(false);
        SmokeReport.Perf(Line("SEEDED", PerfWorkload.SessionCount));
    }

    private static async Task SetSaveAsync()
    {
        IReadOnlyList<TimeSpan?> trials = await SetSaveBenchmark.RunAsync(AppHost.Services.Sessions, SET_SAVE_TRIALS, CancellationToken.None).ConfigureAwait(false);
        for (int trial = 0; trial < trials.Count; trial++)
        {
            SmokeReport.Perf(Sample(SET_SAVE, trial, trials[trial]));
        }
    }

    private static async Task NavigationAsync(WorkoutApp app)
    {
        Guid detail = PerfWorkload.SessionId(PerfWorkload.SessionCount - 1);
        IReadOnlyList<NavigationTrial> trials = await app.MeasureNavigationAsync(detail, NAVIGATION_ROUNDS, CancellationToken.None).ConfigureAwait(true);
        for (int trial = 0; trial < trials.Count; trial++)
        {
            SmokeReport.Perf(Sample(trials[trial].Transition, trial, trials[trial].Duration));
        }
    }

    private static string Sample(string operation, int trial, TimeSpan? duration)
    {
        return duration is { } time
            ? string.Create(CultureInfo.InvariantCulture, $"SAMPLE {operation} {trial} {time.TotalMilliseconds:F2}")
            : string.Create(CultureInfo.InvariantCulture, $"SAMPLE {operation} {trial} FAIL");
    }

    private static string Line(string word, int count)
    {
        return string.Create(CultureInfo.InvariantCulture, $"{word} {count}");
    }
}

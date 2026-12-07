using System;
using System.Collections.Generic;
using System.Threading;
using Android.Util;

namespace Kynex.Android.Smoke;

/// <summary>
/// Collects smoke check results and writes them to logcat (tag KynexSmoke).
/// Details must never contain heart rate values or other health data (C-004).
/// </summary>
internal static class SmokeReport
{
    private const string TAG = "KynexSmoke";
    private const string PERF_TAG = "KynexPerf";
    private static readonly Lock s_gate = new();
    private static readonly List<SmokeResult> s_results = [];
    private static Action<SmokeResult>? s_listener;

    /// <summary>Sets the one listener for new results and returns the results reported before it.</summary>
    /// <param name="listener">The listener. It runs inside the report lock, so it must return quickly.</param>
    /// <returns>The results reported so far. The listener receives each later result.</returns>
    public static IReadOnlyList<SmokeResult> Subscribe(Action<SmokeResult> listener)
    {
        lock (s_gate)
        {
            s_listener = listener;
            return [.. s_results];
        }
    }

    /// <summary>Reports a passed check.</summary>
    /// <param name="check">The check ID from <see cref="SmokeChecks"/>.</param>
    /// <param name="detail">A detail without health data.</param>
    public static void Pass(string check, string detail = "")
    {
        Report(check, SmokeOutcome.PASS, detail);
    }

    /// <summary>Reports a failed check.</summary>
    /// <param name="check">The check ID from <see cref="SmokeChecks"/>.</param>
    /// <param name="detail">The reason, without health data.</param>
    public static void Fail(string check, string detail)
    {
        Report(check, SmokeOutcome.FAIL, detail);
    }

    /// <summary>Reports a check that did not run.</summary>
    /// <param name="check">The check ID from <see cref="SmokeChecks"/>.</param>
    /// <param name="detail">The reason.</param>
    public static void NotRun(string check, string detail)
    {
        Report(check, SmokeOutcome.NOT_RUN, detail);
    }

    /// <summary>Writes the line that tells the smoke script the harness finished.</summary>
    public static void Done()
    {
        _ = Log.Info(TAG, "DONE");
    }

    /// <summary>Writes one PERF-001 line to logcat (tag KynexPerf). A line holds a time or a count, never health data.</summary>
    /// <param name="line">The line, for example "SAMPLE setsave 3 12.41".</param>
    public static void Perf(string line)
    {
        _ = Log.Info(PERF_TAG, line);
    }

    private static void Report(string check, SmokeOutcome outcome, string detail)
    {
        SmokeResult result = new(check, outcome, detail);
        _ = Log.Info(TAG, $"RESULT {check} {outcome} {detail}".TrimEnd());
        lock (s_gate)
        {
            s_results.Add(result);
            s_listener?.Invoke(result);
        }
    }
}

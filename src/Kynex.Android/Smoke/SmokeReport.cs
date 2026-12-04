using System;
using System.Collections.Generic;
using System.Threading;
using Android.Util;

namespace Kynex.Android.Smoke;

/// <summary>The outcome of one smoke check.</summary>
internal enum SmokeOutcome
{
    PASS,
    FAIL,
    NOT_RUN,
}

/// <summary>The result of one smoke check.</summary>
internal sealed record SmokeResult(string Check, SmokeOutcome Outcome, string Detail);

/// <summary>
/// Collects smoke check results and writes them to logcat (tag KynexSmoke).
/// Details must never contain heart rate values or other health data (C-004).
/// </summary>
internal static class SmokeReport
{
    private const string TAG = "KynexSmoke";
    private static readonly Lock s_gate = new();
    private static readonly List<SmokeResult> s_results = [];

    public static event Action<SmokeResult>? Reported;

    public static IReadOnlyList<SmokeResult> Results
    {
        get
        {
            lock (s_gate)
            {
                return [.. s_results];
            }
        }
    }

    public static void Pass(string check, string detail = "")
    {
        Report(check, SmokeOutcome.PASS, detail);
    }

    public static void Fail(string check, string detail)
    {
        Report(check, SmokeOutcome.FAIL, detail);
    }

    public static void NotRun(string check, string detail)
    {
        Report(check, SmokeOutcome.NOT_RUN, detail);
    }

    public static void Done()
    {
        _ = Log.Info(TAG, "DONE");
    }

    private static void Report(string check, SmokeOutcome outcome, string detail)
    {
        SmokeResult result = new(check, outcome, detail);
        lock (s_gate)
        {
            s_results.Add(result);
        }

        _ = Log.Info(TAG, $"RESULT {check} {outcome} {detail}".TrimEnd());
        Reported?.Invoke(result);
    }
}

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Infrastructure.Benchmarks;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// Measures each PERF-001 navigation step (AC-039) on the workstation, in a headless window with the full data set. It
/// splits each step into the store read, the screen activation (the read and the view model) and the layout and render.
/// It is explicit: run it with scripts/perf-001-headless.sh. It checks only that each step shows its screen, so the
/// time of the machine cannot fail it. The result goes to perf-001-headless.md in the test output folder.
/// </summary>
public sealed class NavigationStageMeasurement : IDisposable
{
    private const int ROUNDS = 5;

    private readonly TestWorkspace _workspace = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact(Explicit = true)]
    public Task EachNavigationStepIsMeasuredByStage()
    {
        return Ui.RunAsync(async () =>
        {
            await PerfWorkload.SeedAsync(_workspace.Store, PerfWorkload.SessionCount, DateOnly.FromDateTime(TestWorkspace.T0.UtcDateTime), TestWorkspace.Cancel).ConfigureAwait(true);
            Guid detail = PerfWorkload.SessionId(PerfWorkload.SessionCount - 1);
            (Window window, Navigator navigator) = await UiTree.ShowAppAsync(_workspace).ConfigureAwait(true);
            (string Name, Func<Task> Read, Func<Task> Go, Func<bool> Shown)[] steps =
            [
                ("home-history", ReadHistoryAsync, () => navigator.ShowTabAsync(Tab.History), () => navigator.Current is HistoryViewModel),
                ("history-detail", () => _workspace.Services.Sessions.Progress.FindAsync(detail, TestWorkspace.Cancel), () => navigator.ShowDetailAsync(detail), () => navigator.Current is WorkoutDetailViewModel { Overview.Count: > 0 }),
                ("detail-history", ReadHistoryAsync, navigator.GoBackAsync, () => navigator.Current is HistoryViewModel),
                ("history-progress", () => _workspace.Services.Sessions.Progress.ListAsync(TestWorkspace.T0.AddDays(-28), TestWorkspace.Cancel), () => navigator.ShowTabAsync(Tab.Progress), () => navigator.Current is ProgressViewModel),
                ("progress-workouts", () => Task.CompletedTask, () => navigator.ShowTabAsync(Tab.Workouts), () => navigator.Current is WorkoutsViewModel),
                ("workouts-home", () => Task.CompletedTask, navigator.ShowHomeAsync, () => navigator.Current is HomeViewModel),
            ];
            Dictionary<string, List<(double Read, double Activate, double Layout)>> results = steps.ToDictionary(static step => step.Name, static _ => new List<(double, double, double)>(), StringComparer.Ordinal);

            for (int round = 0; round <= ROUNDS; round++)
            {
                foreach ((string name, Func<Task> read, Func<Task> go, Func<bool> shown) in steps)
                {
                    double readTime = await TimeAsync(read).ConfigureAwait(true);
                    double activate = await TimeAsync(go).ConfigureAwait(true);
                    long begin = Stopwatch.GetTimestamp();
                    UiTree.Settle();
                    double layout = Stopwatch.GetElapsedTime(begin).TotalMilliseconds;
                    Assert.True(shown(), name);
                    if (round > 0)
                    {
                        results[name].Add((readTime, activate, layout));
                    }
                }
            }

            window.Close();
            Write(results);
        });
    }

    private async Task ReadHistoryAsync()
    {
        _ = await _workspace.Services.Sessions.ListSummariesAsync(TestWorkspace.Cancel).ConfigureAwait(true);
    }

    private static async Task<double> TimeAsync(Func<Task> action)
    {
        long begin = Stopwatch.GetTimestamp();
        await action().ConfigureAwait(true);
        return Stopwatch.GetElapsedTime(begin).TotalMilliseconds;
    }

    private static void Write(Dictionary<string, List<(double Read, double Activate, double Layout)>> results)
    {
        StringBuilder text = new();
        _ = text.AppendLine("| Step | Store read | Activation | Layout and render | Activation + layout |");
        _ = text.AppendLine("| --- | --- | --- | --- | --- |");
        foreach ((string name, List<(double Read, double Activate, double Layout)> trials) in results)
        {
            _ = text.AppendLine(CultureInfo.InvariantCulture, $"| `{name}` | {Range(trials.Select(static trial => trial.Read))} | {Range(trials.Select(static trial => trial.Activate))} | {Range(trials.Select(static trial => trial.Layout))} | {Range(trials.Select(static trial => trial.Activate + trial.Layout))} |");
        }

        string path = Path.Combine(AppContext.BaseDirectory, "perf-001-headless.md");
        File.WriteAllText(path, text.ToString());
        TestContext.Current.SendDiagnosticMessage(text.ToString());
    }

    private static string Range(IEnumerable<double> values)
    {
        double[] sorted = [.. values.Order()];
        return string.Create(CultureInfo.InvariantCulture, $"{sorted[0]:F0} to {sorted[^1]:F0} ms (median {sorted[sorted.Length / 2]:F0})");
    }
}

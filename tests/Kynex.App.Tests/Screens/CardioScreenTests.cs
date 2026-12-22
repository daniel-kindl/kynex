using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.App.Text;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>R11: the name of a cardio activity in a finished workout opens its page, with one metric at a time over all completed workouts.</summary>
public sealed class CardioScreenTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task ThePageStartsWithThePaceAndTheFasterPaceIsHigher()
    {
        CardioViewModel page = await OpenTwoRunsAsync();

        Assert.Equal("[CardioRunning]", page.TitleText);
        Assert.Equal(["[MetricPace]", "[MetricDistance]", "[MetricHeartRate]"], page.Metrics.Select(static metric => metric.Name), StringComparer.Ordinal);
        Assert.Equal([true, false, false], page.Metrics.Select(static metric => metric.IsSelected));
        // 30 min over 5 km, then 31 min over 5 km.
        Assert.Equal([("Latest · 8 Dec", "6:12 /km"), ("Best · 5 Dec", "6:00 /km")], Lines(page));
        Assert.Equal([360d, 372d], page.Chart!.Points.Select(static point => point.Value));
        Assert.Equal(["6:15", "6:10", "6:05", "6:00"], page.Chart.Ticks.Select(static tick => tick.Text), StringComparer.Ordinal);
    }

    [Fact]
    public async Task TheDistanceHasABestAndTheHeartRateHasTheFirst()
    {
        CardioViewModel page = await OpenTwoRunsAsync();

        await page.Metrics[1].SelectCommand.ExecuteAsync();

        Assert.Equal([("Latest · 8 Dec", "5 km"), ("Best · 5 Dec", "5 km")], Lines(page));

        await page.Metrics[2].SelectCommand.ExecuteAsync();

        Assert.Equal([("Latest · 8 Dec", "148 bpm"), ("First · 5 Dec", "155 bpm")], Lines(page));
    }

    [Fact]
    public async Task ThePageShowsMiles()
    {
        await _workspace.Services.Settings.SetDisplayUnitsAsync(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Miles), TestWorkspace.Cancel);
        CardioViewModel page = await OpenTwoRunsAsync();

        // 360 s × 1.609344 = 579.36 s and 372 s × 1.609344 = 598.68 s.
        Assert.Equal(["9:59 /mi", "9:39 /mi"], page.Values.Select(static line => line.Value), StringComparer.Ordinal);

        await page.Metrics[1].SelectCommand.ExecuteAsync();

        Assert.Equal("3.11 mi", page.Values[0].Value);
    }

    [Fact]
    public async Task ThePageStartsWithTheFirstMetricThatHasAValue()
    {
        CardioViewModel page = await OpenAsync(await _workspace.FinishedCardioAsync(CardioType.Running, TimeSpan.FromMinutes(30), metres: null, beatsPerMinute: 150));

        Assert.Equal([false, false, true], page.Metrics.Select(static metric => metric.IsSelected));

        await page.Metrics[0].SelectCommand.ExecuteAsync();

        Assert.False(page.HasChart);
        Assert.Empty(page.Values);

        await page.Metrics[2].SelectCommand.ExecuteAsync();

        Assert.Equal("150 bpm", page.Values[0].Value);
    }

    [Fact]
    public async Task IndoorCyclingShowsItsTime()
    {
        CardioViewModel page = await OpenAsync(await _workspace.FinishedCardioAsync(CardioType.IndoorCycling, TimeSpan.FromMinutes(45), metres: null, beatsPerMinute: null));

        Assert.Equal(["[MetricTime]", "[MetricDistance]", "[MetricHeartRate]"], page.Metrics.Select(static metric => metric.Name), StringComparer.Ordinal);
        Assert.Equal("45:00", page.Values[0].Value);
    }

    [Fact]
    public async Task AFailedReadSaysSoAndShowsNoTrend()
    {
        Guid sessionId = await _workspace.FinishedCardioAsync(CardioType.Running, TimeSpan.FromMinutes(30), 5000, beatsPerMinute: null);
        WorkoutDetailViewModel detail = await ShowDetailAsync(sessionId);
        _ = _workspace.Sessions.FailedReads.Add("read-cardio");

        await Assert.Single(detail.Activities).OpenCommand.ExecuteAsync();

        CardioViewModel page = Assert.IsType<CardioViewModel>(_navigator.Current);
        Assert.True(page.HasStatus);
        Assert.False(page.HasTrend);
    }

    [Fact]
    public async Task ThePageReadsTheSensorDataOnlyForTheHeartRateAndOnce()
    {
        CardioViewModel page = await OpenTwoRunsAsync();
        Assert.DoesNotContain("read-cardio-heart-rate", _workspace.Sessions.Reads, StringComparer.Ordinal);

        await page.Metrics[2].SelectCommand.ExecuteAsync();
        int reads = _workspace.Sessions.Reads.Count;
        await page.Metrics[0].SelectCommand.ExecuteAsync();
        await page.Metrics[2].SelectCommand.ExecuteAsync();

        Assert.Equal(2, page.Chart!.Points.Count);
        Assert.Equal(reads, _workspace.Sessions.Reads.Count);
    }

    [Fact]
    public async Task ASlowReadSaysSoAndDoesNotReplaceAMetricThatTheUserChoseMeanwhile()
    {
        CardioViewModel page = await OpenTwoRunsAsync();
        TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.HeldReads["read-cardio-heart-rate"] = held.Task;

        Task read = page.Metrics[2].SelectCommand.ExecuteAsync();

        Assert.Equal("[CardioLoading]", page.NoValueText);
        Assert.False(page.HasChart);
        Assert.Empty(page.Values);

        await page.Metrics[1].SelectCommand.ExecuteAsync();
        held.SetResult();
        await read.ConfigureAwait(true);

        Assert.Equal([false, true, false], page.Metrics.Select(static metric => metric.IsSelected));
        Assert.Equal("5 km", page.Values[0].Value);
    }

    [Fact]
    public async Task AFailedReadOfTheHeartRateSaysSoAndKeepsTheOtherMetrics()
    {
        CardioViewModel page = await OpenTwoRunsAsync();
        _ = _workspace.Sessions.FailedReads.Add("read-cardio-heart-rate");

        await page.Metrics[2].SelectCommand.ExecuteAsync();

        Assert.True(page.HasStatus);
        Assert.Empty(page.NoValueText);

        await page.Metrics[0].SelectCommand.ExecuteAsync();

        Assert.False(page.HasStatus);
        Assert.True(page.HasChart);

        _ = _workspace.Sessions.FailedReads.Remove("read-cardio-heart-rate");
        await page.Metrics[2].SelectCommand.ExecuteAsync();

        Assert.Equal("148 bpm", page.Values[0].Value);
    }

    [Fact]
    public async Task LeavingThePageStopsTheReadOfTheHeartRate()
    {
        CardioViewModel page = await OpenTwoRunsAsync();
        TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.HeldReads["read-cardio-heart-rate"] = held.Task;
        Task read = page.Metrics[2].SelectCommand.ExecuteAsync();

        Assert.True(await _navigator.GoBackAsync());
        held.SetResult();
        await read.ConfigureAwait(true);

        // The list of the workouts was the held read. No ledger is read after it.
        _ = Assert.Single(_workspace.Sessions.Reads, static name => string.Equals(name, "read-cardio-heart-rate", StringComparison.Ordinal));
        Assert.False(page.HasChart);
        Assert.False(page.HasStatus);
    }

    [Fact]
    public async Task AChoiceOfTheHeartRateJoinsTheReadThatThePageStarted()
    {
        TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.HeldReads["read-cardio-heart-rate"] = held.Task;
        CardioViewModel page = await OpenAsync(await _workspace.FinishedCardioAsync(CardioType.Running, TimeSpan.FromMinutes(30), metres: null, beatsPerMinute: 150));

        Task chosen = page.Metrics[2].SelectCommand.ExecuteAsync();

        Assert.Equal("[CardioLoading]", page.NoValueText);
        _ = Assert.Single(_workspace.Sessions.Reads, static name => string.Equals(name, "read-cardio-heart-rate", StringComparison.Ordinal));
        held.SetResult();
        await chosen.ConfigureAwait(true);
        Assert.Equal("150 bpm", page.Values[0].Value);
    }

    [Fact]
    public async Task LeavingThePageStopsTheReadThatThePageStarted()
    {
        TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.HeldReads["read-cardio-heart-rate"] = held.Task;
        CardioViewModel page = await OpenAsync(await _workspace.FinishedCardioAsync(CardioType.Running, TimeSpan.FromMinutes(30), metres: null, beatsPerMinute: 150));
        Task chosen = page.Metrics[2].SelectCommand.ExecuteAsync();

        Assert.True(await _navigator.GoBackAsync());
        held.SetResult();
        await chosen.ConfigureAwait(true);

        _ = Assert.Single(_workspace.Sessions.Reads, static name => string.Equals(name, "read-cardio-heart-rate", StringComparison.Ordinal));
        Assert.False(page.HasStatus);
        Assert.False(page.HasChart);
    }

    [Fact]
    public async Task APageThatTheUserLeftWhileItOpenedDoesNotReadTheHeartRate()
    {
        _ = await _workspace.FinishedCardioAsync(CardioType.Running, TimeSpan.FromMinutes(30), metres: null, beatsPerMinute: 150);
        await _navigator.StartAsync(_workspace.Context(_navigator, new PageText()));
        TaskCompletionSource held = new(TaskCreationOptions.RunContinuationsAsynchronously);
        _workspace.Sessions.HeldReads["read-cardio"] = held.Task;
        CardioViewModel page = new(_workspace.Context(_navigator, new PageText()), CardioType.Running);
        Task opened = page.ActivateAsync();

        page.Deactivate();
        held.SetResult();
        await opened.ConfigureAwait(true);

        Assert.DoesNotContain("read-cardio-heart-rate", _workspace.Sessions.Reads, StringComparer.Ordinal);
    }

    private static IEnumerable<(string Label, string Value)> Lines(CardioViewModel page)
    {
        return page.Values.Select(static line => (line.Label, line.Value));
    }

    private async Task<CardioViewModel> OpenTwoRunsAsync()
    {
        _ = await _workspace.FinishedCardioAsync(CardioType.Running, TimeSpan.FromMinutes(30), 5000, 155).ConfigureAwait(false);
        _workspace.Clock.Advance(TimeSpan.FromDays(3));
        return await OpenAsync(await _workspace.FinishedCardioAsync(CardioType.Running, TimeSpan.FromMinutes(31), 5000, 148).ConfigureAwait(false)).ConfigureAwait(false);
    }

    private async Task<CardioViewModel> OpenAsync(Guid sessionId)
    {
        WorkoutDetailViewModel detail = await ShowDetailAsync(sessionId).ConfigureAwait(false);
        await Assert.Single(detail.Activities).OpenCommand.ExecuteAsync().ConfigureAwait(false);
        return Assert.IsType<CardioViewModel>(_navigator.Current);
    }

    private async Task<WorkoutDetailViewModel> ShowDetailAsync(Guid sessionId)
    {
        await _navigator.StartAsync(_workspace.Context(_navigator, new PageText())).ConfigureAwait(false);
        await _navigator.ShowDetailAsync(sessionId).ConfigureAwait(false);
        return Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
    }

    /// <summary>The shared fake text with the texts that only this page shows in English.</summary>
    private sealed class PageText : ITextSource
    {
        private readonly FakeText _shared = new();

        public string Get(string key)
        {
            return Own(key) ?? _shared.Get(key);
        }

        public bool TryGet(string key, [NotNullWhen(true)] out string? text)
        {
            text = Own(key);
            return text is not null || _shared.TryGet(key, out text);
        }

        private static string? Own(string key)
        {
            return key switch
            {
                TextKey.EXERCISE_LATEST => "Latest · {0}",
                TextKey.EXERCISE_BEST => "Best · {0}",
                TextKey.CARDIO_FIRST => "First · {0}",
                TextKey.PACE_KILOMETRES => "{0} /km",
                TextKey.PACE_MILES => "{0} /mi",
                TextKey.DISTANCE_KILOMETRES => "{0} km",
                TextKey.DISTANCE_MILES => "{0} mi",
                TextKey.HEART_RATE_BPM => "{0} bpm",
                _ => null,
            };
        }
    }
}

using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Progress;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// R15 and HR-001 (UI): the detail of a workout shows the heart rate coverage, the average, the peak and the time in
/// each zone. No coverage shows Unavailable and no number. "Recalculate using current zones" adds a derived view and
/// keeps the readings and the zones from the start.
/// </summary>
public sealed class WorkoutHeartRateTests : IDisposable
{
    private static readonly (string Label, string Value)[] s_zoneTimes =
    [
        ("Zone 1", "0:00"),
        ("Zone 2", "0:00"),
        ("Zone 3", "0:02"),
        ("Zone 4", "0:05"),
        ("Zone 5", "0:00"),
        ("[DetailOutOfRange]", "0:00"),
    ];

    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task AWorkoutWithoutHeartRateShowsUnavailableAndNoNumber()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 1);

        WorkoutDetailViewModel detail = await OpenDetailAsync(sessionId);

        Assert.False(detail.HeartRate.HasLedger);
        Assert.True(detail.HeartRate.IsUnavailable);
        Assert.Equal("[HeartRateNoCoverage]", detail.HeartRate.AvailabilityText);
        Assert.Empty(detail.HeartRate.Lines);
        Assert.Empty(detail.HeartRate.Zones);
        Assert.Equal("[ZonesNoneAtStart]", detail.HeartRate.ZonesText);
    }

    [Fact]
    public async Task AWorkoutWithReadingsShowsTheCoverageTheAverageThePeakAndTheZoneTimes()
    {
        await _workspace.SaveMaximumAsync(200);
        Guid sessionId = await _workspace.FinishedWithReadingsAsync();

        WorkoutDetailViewModel detail = await OpenDetailAsync(sessionId);

        Assert.True(detail.HeartRate.HasLedger);
        Assert.False(detail.HeartRate.IsUnavailable);
        Assert.Equal(
            [("[DetailCoverage]", "0:07 of 0:10 (70%)"), ("[DetailHeartRate]", "161 bpm"), ("[DetailPeakHeartRate]", "165 bpm")],
            detail.HeartRate.Lines.Select(static line => (line.Label, line.Value)));
        Assert.Equal(s_zoneTimes, detail.HeartRate.Zones.Select(static line => (line.Label, line.Value)));
        Assert.Equal("From the start, maximum 200 bpm", detail.HeartRate.ZonesText);
    }

    [Fact]
    public async Task TheChartShowsTheCoveredTimeAndMarksTheGapAndEachZoneHasItsShare()
    {
        await _workspace.SaveMaximumAsync(200);
        Guid sessionId = await _workspace.FinishedWithReadingsAsync();

        WorkoutDetailViewModel detail = await OpenDetailAsync(sessionId);

        // 150 bpm covers 0 to 2 s, the disconnect leaves 2 to 5 s uncovered, and 165 bpm covers 5 to 10 s.
        Assert.True(detail.HeartRate.HasChart);
        Assert.Equal([150, 165], detail.HeartRate.Chart!.Points.Select(static point => point.BeatsPerMinute));
        Assert.Equal(TimeSpan.FromSeconds(3), detail.HeartRate.Chart.Points[1].Start - detail.HeartRate.Chart.Points[0].End);
        Assert.True(detail.HeartRate.HasGaps);
        Assert.Equal([100, 120, 140, 160, 180, 200], detail.HeartRate.Chart.Boundaries);
        Assert.NotEmpty(detail.HeartRate.ChartName);
        Assert.Equal([0, 0, 2 / 7d * 100, 5 / 7d * 100, 0, 0], detail.HeartRate.Zones.Select(static zone => zone.Share), new ShareComparer());
        Assert.Equal([1, 2, 3, 4, 5, 0], detail.HeartRate.Zones.Select(static zone => zone.Level));
    }

    [Fact]
    public async Task AWorkoutWithoutReadingsHasNoChart()
    {
        Guid sessionId = await _workspace.FinishedWithSensorOnlyAsync();

        WorkoutDetailViewModel detail = await OpenDetailAsync(sessionId);

        Assert.False(detail.HeartRate.HasChart);
        Assert.False(detail.HeartRate.HasGaps);
    }

    [Fact]
    public async Task ConfiguredZonesWithoutCoverageShowThatZoneTimesAreUnavailable()
    {
        await _workspace.SaveMaximumAsync(200);
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 1);

        WorkoutDetailViewModel detail = await OpenDetailAsync(sessionId);

        Assert.True(detail.HeartRate.IsUnavailable);
        Assert.Empty(detail.HeartRate.Zones);
        Assert.Equal("[ZonesUnavailable]", detail.HeartRate.ZonesText);
    }

    [Fact]
    public async Task RecalculateUsesTheCurrentZonesAndKeepsTheReadingsAndTheZonesFromTheStart()
    {
        Guid sessionId = await _workspace.FinishedWithReadingsAsync();
        WorkoutDetailViewModel detail = await OpenDetailAsync(sessionId);
        (string, string)[] linesBefore = [.. detail.HeartRate.Lines.Select(static line => (line.Label, line.Value))];
        Assert.Empty(detail.HeartRate.Zones);
        Assert.Equal("[ZonesNoneAtStart]", detail.HeartRate.ZonesText);
        await _workspace.SaveMaximumAsync(200);

        await detail.HeartRate.RecalculateCommand.ExecuteAsync();

        Assert.Equal("[StatusZonesRecalculated]", detail.HeartRate.Status);
        Assert.Equal(linesBefore, detail.HeartRate.Lines.Select(static line => (line.Label, line.Value)));
        Assert.Equal(s_zoneTimes, detail.HeartRate.Zones.Select(static line => (line.Label, line.Value)));
        Assert.Equal("Recalculated on 12/5/2026, maximum 200 bpm", detail.HeartRate.ZonesText);
        WorkoutProgress stored = (await _workspace.Services.Sessions.Progress.FindAsync(sessionId, TestWorkspace.Cancel))!;
        Assert.False(stored.Original!.Zones.IsConfigured);
        Assert.Equal(1, stored.Current!.Revision);
    }

    [Fact]
    public async Task RecalculateWithoutZoneSettingsShowsAStatusAndChangesNothing()
    {
        Guid sessionId = await _workspace.FinishedWithReadingsAsync();
        WorkoutDetailViewModel detail = await OpenDetailAsync(sessionId);

        await detail.HeartRate.RecalculateCommand.ExecuteAsync();

        Assert.Equal("[StatusZonesNotConfigured]", detail.HeartRate.Status);
        Assert.Equal(0, (await _workspace.Services.Sessions.Progress.FindAsync(sessionId, TestWorkspace.Cancel))!.Current!.Revision);
    }

    [Fact]
    public async Task TheSummaryAfterFinishShowsTheHeartRateButNoRecalculation()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator));
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 1);
        await _navigator.ShowSummaryAsync(sessionId);

        WorkoutDetailViewModel summary = Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);

        Assert.True(summary.HeartRate.IsUnavailable);
        Assert.False(summary.HeartRate.CanRecalculate);
        Assert.True((await OpenDetailAsync(sessionId)).HeartRate.CanRecalculate);
    }

    [Fact]
    public async Task EditZonesOpensTheZoneSettingsAndBackReturnsToTheDetail()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync(sets: 1);
        WorkoutDetailViewModel detail = await OpenDetailAsync(sessionId);

        await detail.HeartRate.EditZonesCommand.ExecuteAsync();
        HeartRateZonesViewModel zones = Assert.IsType<HeartRateZonesViewModel>(_navigator.Current);
        await zones.BackCommand.ExecuteAsync();

        Assert.Same(detail, _navigator.Current);
    }

    private async Task<WorkoutDetailViewModel> OpenDetailAsync(Guid sessionId)
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowDetailAsync(sessionId).ConfigureAwait(false);
        return Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
    }

    private sealed class ShareComparer : System.Collections.Generic.IEqualityComparer<double>
    {
        public bool Equals(double x, double y)
        {
            return Math.Abs(x - y) < 0.001;
        }

        public int GetHashCode(double obj)
        {
            return 0;
        }
    }
}

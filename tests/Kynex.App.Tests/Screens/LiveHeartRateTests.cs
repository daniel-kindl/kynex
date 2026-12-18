using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.App.Views;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// R15 during a workout: the zone, the five-minute trend and the change since the set come only from live values. A
/// state that is not live breaks the trend, and a paused workout adds nothing.
/// </summary>
public sealed class LiveHeartRateTests : IDisposable
{
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Polar H10 A1B2C3");

    /// <summary>A maximum of 200 bpm: zones from 100, 120, 140, 160 and 180 bpm up to 200 bpm.</summary>
    private static readonly ZoneSnapshot s_zones = ZoneSnapshot.Freeze(Settings());

    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task ALiveValueShowsItsZoneAndWhereItIsInTheZones()
    {
        LiveHeartRate live = await LoadAsync();

        live.Show(Live(150), At(1), isActive: true, restStartedAt: null);

        Assert.Equal(3, live.Zone);
        Assert.Equal("Zone 3", live.ZoneText);
        Assert.Equal(0.5, live.ZonePosition, precision: 6);
        Assert.True(live.HasTrend);
    }

    [Fact]
    public async Task AValueThatIsNotLiveHasNoZoneAndBreaksTheTrend()
    {
        LiveHeartRate live = await LoadAsync();

        live.Show(Live(150), At(1), isActive: true, restStartedAt: null);
        live.Show(Live(152), At(2), isActive: true, restStartedAt: null);
        live.Show(new HeartRateCaptureState(HeartRateStatus.Stale, s_strap, BeatsPerMinute: null), At(3), isActive: true, restStartedAt: null);
        Assert.False(live.HasZone);
        live.Show(Live(154), At(4), isActive: true, restStartedAt: null);

        HeartRatePoint[] points = [.. live.Trend!.Points];
        Assert.Equal(3, points.Length);
        Assert.Equal(points[0].End, points[1].Start);
        Assert.Equal(At(4), points[2].Start);
        Assert.True(points[2].Start > points[1].End);
    }

    [Fact]
    public async Task APausedWorkoutAddsNoValue()
    {
        LiveHeartRate live = await LoadAsync();

        live.Show(Live(150), At(1), isActive: false, restStartedAt: null);

        Assert.False(live.HasTrend);
        Assert.False(live.HasZone);
    }

    [Fact]
    public async Task TheChangeSinceTheSetComparesTheLiveValueWithTheValueAtTheEndOfTheSet()
    {
        LiveHeartRate live = await LoadAsync();

        live.Show(Live(160), At(10), isActive: true, restStartedAt: null);
        live.Show(Live(130), At(11), isActive: true, restStartedAt: At(10));

        Assert.Equal("−30 bpm since the set", live.RecoveryText);

        live.Show(new HeartRateCaptureState(HeartRateStatus.Reconnecting, s_strap, BeatsPerMinute: null), At(12), isActive: true, restStartedAt: At(10));
        Assert.False(live.HasRecovery);
    }

    [Fact]
    public async Task ADisconnectBeforeTheEndOfTheSetLeavesNoChangeAfterTheReconnect()
    {
        LiveHeartRate live = await LoadAsync();

        live.Show(Live(160), At(8), isActive: true, restStartedAt: null);
        live.Show(new HeartRateCaptureState(HeartRateStatus.Reconnecting, s_strap, BeatsPerMinute: null), At(9), isActive: true, restStartedAt: null);
        live.Show(new HeartRateCaptureState(HeartRateStatus.Reconnecting, s_strap, BeatsPerMinute: null), At(10), isActive: true, restStartedAt: At(10));
        live.Show(Live(130), At(12), isActive: true, restStartedAt: At(10));

        Assert.False(live.HasRecovery);
    }

    [Fact]
    public async Task TheValueAtTheEndOfTheSetStaysForARestLongerThanTheTrend()
    {
        LiveHeartRate live = await LoadAsync();

        live.Show(Live(160), At(10), isActive: true, restStartedAt: null);
        live.Show(Live(158), At(11), isActive: true, restStartedAt: At(10));
        for (int second = 12; second <= 400; second++)
        {
            live.Show(Live(120), At(second), isActive: true, restStartedAt: At(10));
        }

        Assert.Equal("−40 bpm since the set", live.RecoveryText);
    }

    [Fact]
    public async Task TheTrendShowsTheNewestLiveValue()
    {
        LiveHeartRate live = await LoadAsync();

        live.Show(Live(150), At(1), isActive: true, restStartedAt: null);
        live.Show(Live(160), At(2), isActive: true, restStartedAt: null);

        Assert.Equal(160, Assert.IsType<HeartRatePoint[]>(HeartRateChart.Visible(live.Trend!), exactMatch: true)[^1].BeatsPerMinute);
        Assert.True(live.Trend!.MarksLast);
    }

    [Fact]
    public async Task AfterAReopenInALongRestTheLedgerGivesTheValueAtTheEndOfTheSet()
    {
        (LiveHeartRate live, WorkoutSession session) = await StartAsync();
        live.Load(session, [], s_zones, At(0));
        live.Show(new HeartRateCaptureState(HeartRateStatus.Connecting, s_strap, BeatsPerMinute: null), At(400), isActive: true, restStartedAt: At(10));
        HeartRateEntry[] ledger =
        [
            HeartRateEntry.Sample(s_strap, 160, SensorContact.Detected, Receipt(8)),
            HeartRateEntry.Sample(s_strap, 158, SensorContact.Detected, Receipt(11)),
        ];

        live.Load(session, ledger, s_zones, At(400));
        live.Show(Live(118), At(401), isActive: true, restStartedAt: At(10));

        Assert.Equal("−42 bpm since the set", live.RecoveryText);
    }

    [Fact]
    public async Task ADisconnectExactlyAtTheEndOfTheSetLeavesNoChange()
    {
        (LiveHeartRate live, WorkoutSession session) = await StartAsync();
        HeartRateEntry[] ledger =
        [
            HeartRateEntry.Sample(s_strap, 160, SensorContact.Detected, Receipt(8)),
            HeartRateEntry.Event(HeartRateEntryKind.Disconnected, s_strap, Receipt(10)),
        ];

        live.Load(session, ledger, s_zones, At(30));
        live.Show(Live(118), At(31), isActive: true, restStartedAt: At(10));

        Assert.False(live.HasRecovery);
    }

    [Fact]
    public async Task AValueThatStopsBeforeTheFirstRefreshOfTheRestGivesNoChange()
    {
        LiveHeartRate live = await LoadAsync();

        // The value stopped somewhere between 8 s and 11 s. Kynex does not assume that it still held at 10 s.
        live.Show(Live(160), At(8), isActive: true, restStartedAt: null);
        live.Show(new HeartRateCaptureState(HeartRateStatus.Reconnecting, s_strap, BeatsPerMinute: null), At(11), isActive: true, restStartedAt: At(10));
        live.Show(Live(130), At(20), isActive: true, restStartedAt: At(10));

        Assert.False(live.HasRecovery);
    }

    [Fact]
    public async Task WithoutAValueAtTheEndOfTheSetThereIsNoChange()
    {
        LiveHeartRate live = await LoadAsync();

        live.Show(Live(130), At(30), isActive: true, restStartedAt: At(10));

        Assert.False(live.HasRecovery);
    }

    [Fact]
    public async Task TheTrendStartsFromTheLedgerAndKeepsItsGaps()
    {
        (LiveHeartRate live, WorkoutSession session) = await StartAsync();
        HeartRateEntry[] ledger =
        [
            HeartRateEntry.Sample(s_strap, 140, SensorContact.Detected, Receipt(0)),
            HeartRateEntry.Event(HeartRateEntryKind.Disconnected, s_strap, Receipt(2)),
            HeartRateEntry.Sample(s_strap, 150, SensorContact.Detected, Receipt(10)),
        ];

        live.Load(session, ledger, s_zones, At(20));
        live.Show(new HeartRateCaptureState(HeartRateStatus.Stale, s_strap, BeatsPerMinute: null), At(20), isActive: true, restStartedAt: null);

        Assert.Equal(HeartRateMetrics.Intervals(session, ledger, At(20)), live.Trend!.Points);
        Assert.False(live.Trend.MarksLast);
    }

    private async Task<LiveHeartRate> LoadAsync()
    {
        (LiveHeartRate live, WorkoutSession session) = await StartAsync().ConfigureAwait(false);
        live.Load(session, [], s_zones, At(0));
        return live;
    }

    private async Task<(LiveHeartRate Live, WorkoutSession Session)> StartAsync()
    {
        Guid sessionId = (await _workspace.Services.Sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(false)).Session!.Id;
        await _workspace.WhenSettledAsync().ConfigureAwait(false);
        WorkoutProgress progress = (await _workspace.Services.Sessions.Progress.FindAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false))!;
        return (new LiveHeartRate(_workspace.Context(_navigator)), progress.Session);
    }

    private static HeartRateCaptureState Live(int beatsPerMinute)
    {
        return new HeartRateCaptureState(HeartRateStatus.Live, s_strap, beatsPerMinute);
    }

    private static DateTimeOffset At(int seconds)
    {
        return TestWorkspace.T0.AddSeconds(seconds);
    }

    private static HeartRateReceipt Receipt(int seconds)
    {
        return new HeartRateReceipt(At(seconds), TimeSpan.FromSeconds(1000 + seconds));
    }

    private static ZoneSettings Settings()
    {
        Assert.True(ZoneSettings.TryCreate(age: null, 200, ZoneSettings.DefaultPercents, out ZoneSettings? settings));
        return settings;
    }
}

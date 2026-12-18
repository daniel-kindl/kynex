using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Kynex.App.Formatting;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.App.Views;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The heart rate of the open workout beyond the number: its zone, the trend of the last five minutes and the change
/// since the set before the rest. Only a live value has a zone and a change (R15). The trend starts from the ledger, so it
/// follows the coverage rules of HR-001, and then adds each live value. A state that is not live breaks the line, so the
/// trend never bridges a gap.
/// </summary>
/// <param name="context">The screen context.</param>
internal sealed class LiveHeartRate(ScreenContext context) : ObservableObject
{
    private static readonly TimeSpan s_window = TimeSpan.FromMinutes(5);
    private static readonly TimeSpan s_longestSample = TimeSpan.FromSeconds(5);

    private readonly ValueFormatter _formatter = context.Formatter;
    private readonly List<HeartRatePoint> _points = [];
    private ZoneSnapshot _zones = ZoneSnapshot.NotConfigured;
    private DateTimeOffset? _workoutStart;
    private bool _broken = true;
    private DateTimeOffset? _restStartedAt;
    private bool _hasSetEnd;
    private int? _setEndBpm;

    /// <summary>Gets a value indicating whether the workout has zones, so the zone bar shows.</summary>
    public bool HasZones => _zones.IsConfigured;

    /// <summary>Gets the zone of the live value from 1 to 5, or 0 without one.</summary>
    public int Zone
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasZone));
            }
        }
    }

    /// <summary>Gets a value indicating whether the live value has a zone.</summary>
    public bool HasZone => Zone > 0;

    /// <summary>Gets the zone of the live value as text, or an empty text.</summary>
    public string ZoneText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the name of the zone bar for a screen reader.</summary>
    public string ZoneBarName
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets where the live value is in the zones: 0 at the start of zone 1, 1 at the end of zone 5.</summary>
    public double ZonePosition
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the trend of the last five minutes, or null before the first value.</summary>
    public HeartRateChartData? Trend
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasTrend));
            }
        }
    }

    /// <summary>Gets a value indicating whether the trend has a value to show.</summary>
    public bool HasTrend => Trend is { Points.Count: > 0 };

    /// <summary>Gets the change of the heart rate since the set before the rest, or an empty text.</summary>
    public string RecoveryText
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasRecovery));
            }
        }
    } = string.Empty;

    /// <summary>Gets a value indicating whether the change since the set shows.</summary>
    public bool HasRecovery => RecoveryText.Length > 0;

    /// <summary>
    /// Starts the trend from the ledger of the workout and takes its zones. A failed read leaves the trend to the live
    /// values: the heart rate number does not depend on the read.
    /// </summary>
    /// <param name="sessionId">The open workout.</param>
    /// <returns>True when the trend has the ledger.</returns>
    public async Task<bool> LoadAsync(Guid sessionId)
    {
        try
        {
            if (await context.Services.Sessions.Progress.FindAsync(sessionId, ScreenContext.NoCancel).ConfigureAwait(true) is not { } progress)
            {
                return false;
            }

            IReadOnlyList<HeartRateEntry> ledger = await context.Services.HeartRate.ReadLedgerAsync(sessionId, ScreenContext.NoCancel).ConfigureAwait(true);
            Load(progress.Session, ledger, progress.Current?.Zones ?? ZoneSnapshot.NotConfigured, context.Services.Clock.GetUtcNow());
            return true;
        }
        catch (WorkoutStoreException)
        {
            return false;
        }
    }

    /// <summary>Shows the capture state now.</summary>
    /// <param name="now">The time now.</param>
    /// <param name="isActive">True while the workout is active.</param>
    /// <param name="restStartedAt">The end of the set before a running rest, or null without a rest.</param>
    public void Refresh(DateTimeOffset now, bool isActive, DateTimeOffset? restStartedAt)
    {
        Show(context.Services.HeartRate.State, now, isActive, restStartedAt);
    }

    /// <summary>Starts the trend from a ledger and takes the zones of the workout.</summary>
    /// <param name="session">The workout.</param>
    /// <param name="ledger">The heart rate ledger of the workout.</param>
    /// <param name="zones">The zones of the workout.</param>
    /// <param name="now">The time now.</param>
    public void Load(WorkoutSession session, IReadOnlyList<HeartRateEntry> ledger, ZoneSnapshot zones, DateTimeOffset now)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(ledger);
        ArgumentNullException.ThrowIfNull(zones);
        _zones = zones;
        _workoutStart = session.ActivePeriods.Count > 0 ? session.ActivePeriods[0].Start : null;
        _points.Clear();
        // The whole ledger stays until the next value, so a rest that started before the window still finds its set end.
        _points.AddRange(HeartRateMetrics.Intervals(session, ledger, now));
        _broken = true;
        _hasSetEnd = false;
        OnPropertyChanged(nameof(HasZones));
    }

    /// <summary>Shows a capture state: adds a live value to the trend, and updates the zone and the change.</summary>
    /// <param name="state">The capture state.</param>
    /// <param name="now">The time now.</param>
    /// <param name="isActive">True while the workout is active. A paused workout adds no value.</param>
    /// <param name="restStartedAt">The end of the set before a running rest, or null without a rest.</param>
    public void Show(HeartRateCaptureState state, DateTimeOffset now, bool isActive, DateTimeOffset? restStartedAt)
    {
        ArgumentNullException.ThrowIfNull(state);
        int? live = isActive && state is { Status: HeartRateStatus.Live, BeatsPerMinute: { } bpm } ? bpm : null;
        if (live is { } value)
        {
            Add(value, now);
        }
        else
        {
            End(now);
        }

        string recovery = Recovery(live, restStartedAt);
        _ = _points.RemoveAll(point => point.End <= now - s_window);
        ShowZone(live);
        DateTimeOffset from = now - s_window;
        if (_workoutStart is { } start && start > from)
        {
            from = start;
        }

        Trend = _points.Count == 0 || now <= from ? null : new HeartRateChartData([.. _points], from, now, _zones.Boundaries, [], live is not null);
        RecoveryText = recovery;
    }

    private void Add(int bpm, DateTimeOffset now)
    {
        HeartRatePoint? last = _points.Count > 0 ? _points[^1] : null;
        if (last is not null && now <= last.End)
        {
            return;
        }

        // As in the ledger, a value covers the time from its receipt up to the next value. A new value ends the one
        // before when it follows within 5 s without a break. Else the line starts again.
        if (!_broken && last is not null && now - last.End <= s_longestSample)
        {
            _points[^1] = last with { End = now };
        }

        _points.Add(new HeartRatePoint(now, now, bpm));
        _broken = false;
    }

    /// <summary>
    /// Finds the value that covers an instant: a value covers the time up to the next value. The last value covers up to
    /// 5 s while the state stays live. An interval ends before its end time, as in HR-001. A break before the instant
    /// leaves it uncovered.
    /// </summary>
    /// <param name="at">The instant.</param>
    /// <returns>The covering value, or null.</returns>
    private HeartRatePoint? CoveredAt(DateTimeOffset at)
    {
        for (int index = _points.Count - 1; index >= 0; index--)
        {
            HeartRatePoint point = _points[index];
            if (point.Start > at)
            {
                continue;
            }

            bool last = index == _points.Count - 1;
            return at < point.End || (last && !_broken && at - point.Start <= s_longestSample) ? point : null;
        }

        return null;
    }

    /// <summary>
    /// Ends the line at a state that is not live. The last value then covers the time up to this refresh, and at most 5 s,
    /// so a set end before the break still has its value.
    /// </summary>
    /// <param name="now">The time of the refresh.</param>
    private void End(DateTimeOffset now)
    {
        if (!_broken && _points.Count > 0)
        {
            HeartRatePoint last = _points[^1];
            DateTimeOffset end = now - last.Start <= s_longestSample ? now : last.Start + s_longestSample;
            _points[^1] = last with { End = end > last.End ? end : last.End };
        }

        _broken = true;
    }

    private void ShowZone(int? live)
    {
        int zone = live is { } bpm && _zones.ZoneOf(bpm) is { } found ? found : 0;
        Zone = zone;
        ZoneText = zone > 0 ? _formatter.Format(TextKey.ZONE_NAME, _formatter.Count(zone)) : string.Empty;
        ZoneBarName = zone > 0 ? _formatter.Format(TextKey.ZONE_OF, _formatter.Count(zone), _formatter.Count(ZoneSettings.ZoneCount)) : string.Empty;
        if (zone > 0 && live is { } value)
        {
            int lower = _zones.Boundaries[zone - 1];
            int upper = _zones.Boundaries[zone];
            ZonePosition = (zone - 1 + ((value - lower) / (double)Math.Max(1, upper - lower))) / ZoneSettings.ZoneCount;
        }
    }

    private string Recovery(int? live, DateTimeOffset? restStartedAt)
    {
        // The value at the end of the set is kept for the whole rest, so the trend window never drops it.
        if (!_hasSetEnd || restStartedAt != _restStartedAt)
        {
            _restStartedAt = restStartedAt;
            _setEndBpm = restStartedAt is { } at ? CoveredAt(at)?.BeatsPerMinute : null;
            _hasSetEnd = true;
        }

        if (live is not { } now || _setEndBpm is not { } setEnd)
        {
            return string.Empty;
        }

        int change = now - setEnd;
        return change < 0
            ? _formatter.Format(TextKey.HEART_RATE_DROP, _formatter.Count(-change))
            : _formatter.Format(TextKey.HEART_RATE_RISE, _formatter.Count(change));
    }
}

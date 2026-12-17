using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Formatting;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The heart rate of a finished workout (HR-001): the coverage, the average, the peak and the time in each zone. No
/// coverage shows Unavailable and no number. The detail can recalculate the zone times with the current zones. The
/// recalculation keeps the readings and the zones from the start.
/// </summary>
internal sealed class WorkoutHeartRate : ObservableObject
{
    private readonly ScreenContext _context;
    private readonly Guid _sessionId;

    /// <summary>Initializes a new instance of the <see cref="WorkoutHeartRate"/> class.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="sessionId">The finished workout.</param>
    /// <param name="canRecalculate">True when the screen offers the recalculation.</param>
    public WorkoutHeartRate(ScreenContext context, Guid sessionId, bool canRecalculate)
    {
        _context = context;
        _sessionId = sessionId;
        CanRecalculate = canRecalculate;
        AvailabilityText = context.Formatter.Format(TextKey.HEART_RATE_NO_COVERAGE);
        RecalculateCommand = new AsyncCommand(RecalculateAsync, () => CanRecalculate);
        EditZonesCommand = new AsyncCommand(context.Navigator.ShowZonesAsync, () => CanRecalculate);
    }

    /// <summary>Gets a value indicating whether the screen offers the recalculation and the zone settings.</summary>
    public bool CanRecalculate { get; }

    /// <summary>
    /// Gets a value indicating whether the heart rate section shows: an entry of the heart rate ledger of the workout names
    /// a sensor, so a sensor was involved. Each workout has a Stopped entry without a sensor, which does not count. A workout that never had a sensor has no section, not a text about missing data.
    /// </summary>
    public bool HasLedger
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the coverage, the average and the peak. The list is empty without coverage.</summary>
    public ObservableCollection<DetailLine> Lines { get; } = [];

    /// <summary>Gets the time in each zone and the time outside the zones. The list is empty without zone times.</summary>
    public ObservableCollection<DetailLine> Zones { get; } = [];

    /// <summary>Gets a value indicating whether no valid reading covers the workout.</summary>
    public bool IsUnavailable
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the text that shows when no valid reading covers the workout.</summary>
    public string AvailabilityText { get; }

    /// <summary>Gets a value indicating whether the zone times show.</summary>
    public bool HasZones
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the source of the zones, or why the zone times do not show.</summary>
    public string ZonesText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the result of the last recalculation, or null.</summary>
    public string? Status
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasStatus));
            }
        }
    }

    /// <summary>Gets a value indicating whether a status shows.</summary>
    public bool HasStatus => Status is not null;

    /// <summary>Gets the command that recalculates the zone times with the current zones.</summary>
    public AsyncCommand RecalculateCommand { get; }

    /// <summary>Gets the command that opens the zone settings.</summary>
    public AsyncCommand EditZonesCommand { get; }

    /// <summary>Finds out whether a sensor was involved in the workout: an entry of its heart rate ledger names one.</summary>
    /// <returns>True when a sensor was involved.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read the ledger.</exception>
    public async Task<bool> HadSensorAsync()
    {
        IReadOnlyList<HeartRateEntry> ledger = await _context.Services.HeartRate.ReadLedgerAsync(_sessionId, ScreenContext.NoCancel).ConfigureAwait(true);
        return ledger.Any(static entry => entry.Sensor is not null);
    }

    /// <summary>Shows the heart rate of the workout.</summary>
    /// <param name="progress">The workout with its heart rate.</param>
    /// <param name="hasLedger">True when an entry of the heart rate ledger names a sensor.</param>
    public void Show(WorkoutProgress progress, bool hasLedger)
    {
        HasLedger = hasLedger;
        HeartRateSummary heartRate = progress.HeartRate;
        ValueFormatter formatter = _context.Formatter;
        IsUnavailable = !heartRate.IsAvailable;
        Lines.Clear();
        if (heartRate is { IsAvailable: true, RoundedAverageBpm: { } average, PeakBpm: { } peak })
        {
            int percent = (int)Math.Round(heartRate.CoveragePercent, MidpointRounding.AwayFromZero);
            Lines.Add(new DetailLine(
                formatter.Format(TextKey.DETAIL_COVERAGE),
                formatter.Format(TextKey.COVERAGE_VALUE, formatter.Duration(heartRate.Covered), formatter.Duration(heartRate.Eligible), formatter.Count(percent))));
            Lines.Add(new DetailLine(formatter.Format(TextKey.DETAIL_HEART_RATE), formatter.Format(TextKey.HEART_RATE_BPM, formatter.Count(average))));
            Lines.Add(new DetailLine(formatter.Format(TextKey.DETAIL_PEAK_HEART_RATE), formatter.Format(TextKey.HEART_RATE_BPM, formatter.Count(peak))));
        }

        Zones.Clear();
        if (heartRate.Zones.State == ZoneState.Calculated)
        {
            for (int index = 0; index < heartRate.Zones.Durations.Count; index++)
            {
                Zones.Add(new DetailLine(formatter.Format(TextKey.ZONE_NAME, formatter.Count(index + 1)), formatter.Duration(heartRate.Zones.Durations[index])));
            }

            Zones.Add(new DetailLine(formatter.Format(TextKey.DETAIL_OUT_OF_RANGE), formatter.Duration(heartRate.Zones.OutOfRange)));
        }

        HasZones = Zones.Count > 0;
        ZonesText = DescribeZones(progress);
    }

    private string DescribeZones(WorkoutProgress progress)
    {
        ValueFormatter formatter = _context.Formatter;
        return (progress.Current, progress.HeartRate.Zones.State) switch
        {
            ({ Zones.IsConfigured: true }, ZoneState.Unavailable) => formatter.Format(TextKey.ZONES_UNAVAILABLE),
            ({ IsDerived: true, Zones.MaximumBpm: { } maximum } current, ZoneState.Calculated) =>
                formatter.Format(TextKey.ZONES_RECALCULATED, formatter.Date(current.CreatedAt, _context.TimeZone), formatter.Count(maximum)),
            ({ IsDerived: false, Zones.MaximumBpm: { } maximum }, ZoneState.Calculated) => formatter.Format(TextKey.ZONES_FROM_START, formatter.Count(maximum)),
            _ => formatter.Format(TextKey.ZONES_NONE_AT_START),
        };
    }

    private async Task RecalculateAsync()
    {
        ZoneRecalculation result = await _context.Services.Sessions.Progress.RecalculateAsync(_sessionId, ScreenContext.NoCancel).ConfigureAwait(true);
        if (result != ZoneRecalculation.Applied)
        {
            Status = _context.Formatter.Format(result switch
            {
                ZoneRecalculation.NotConfigured => TextKey.STATUS_ZONES_NOT_CONFIGURED,
                ZoneRecalculation.StoreFailed => TextKey.STATUS_SAVE_FAILED,
                ZoneRecalculation.Applied or ZoneRecalculation.NotFound or ZoneRecalculation.InvalidState => TextKey.STATUS_NOT_APPLIED,
                _ => TextKey.STATUS_NOT_APPLIED,
            });
            return;
        }

        WorkoutProgress? progress;
        try
        {
            progress = await _context.Services.Sessions.Progress.FindAsync(_sessionId, ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            progress = null;
        }

        if (progress is null)
        {
            Status = _context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return;
        }

        Show(progress, HasLedger);
        Status = _context.Formatter.Format(TextKey.STATUS_ZONES_RECALCULATED);
    }
}

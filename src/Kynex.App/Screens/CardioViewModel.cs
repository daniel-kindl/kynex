using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.App.Views;
using Kynex.Core.Progress;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The page of a cardio type (R11): one metric at a time over all completed workouts, with its latest and its best value.
/// A heart rate has no best, so it shows the first value. Each value comes from the stored workouts when the page shows.
/// </summary>
internal sealed class CardioViewModel : TrendViewModel
{
    private const decimal METRES_PER_KILOMETRE = 1000m;
    private const decimal KILOMETRES_PER_MILE = 1.609344m;

    private readonly CardioType _type;
    private readonly IReadOnlyList<CardioMetric> _metrics;
    private IReadOnlyList<CardioWorkout> _workouts = [];
    private DistanceUnit _unit = DistanceUnit.Kilometres;
    private CardioMetric _metric;
    private bool _hasHeartRate;
    private CancellationTokenSource? _heartRateRead;

    /// <summary>Initializes a new instance of the <see cref="CardioViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="type">The cardio type.</param>
    public CardioViewModel(ScreenContext context, CardioType type)
        : base(context, TextKey.CARDIO_NO_VALUE)
    {
        _type = type;
        TitleText = CardioNames.Of(context.Formatter, type);
        BackCommand = CreateBackCommand();
        _metrics = CardioHistory.MetricsOf(type);
        Metrics = [.. _metrics.Select(metric => new MetricChoice(context.Formatter.Format(NameKey(metric)), () => SelectAsync(metric)))];
    }

    /// <summary>Gets the name of the cardio type.</summary>
    public string TitleText { get; }

    /// <summary>Gets the command that goes back to the workout.</summary>
    public AsyncCommand BackCommand { get; }

    /// <summary>Gets a value indicating whether the page has read the workouts.</summary>
    public bool HasTrend
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        Task<DisplayUnits> unitsRead = Context.Services.Settings.GetDisplayUnitsAsync(ScreenContext.NoCancel);
        Task<IReadOnlyList<CardioWorkout>> workoutsRead = Context.Services.Sessions.Progress.ReadCardioWithoutHeartRateAsync(_type, ScreenContext.NoCancel);
        try
        {
            await Task.WhenAll(unitsRead, workoutsRead).ConfigureAwait(true);
            _unit = (await unitsRead.ConfigureAwait(true)).Distance;
            _workouts = await workoutsRead.ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return;
        }

        Status = null;
        HasTrend = true;
        _hasHeartRate = false;

        // A run without a distance has no pace, so the page starts with the first metric that has a value. The page does not
        // wait for the heart rate: it shows, and the heart rate follows.
        _ = SelectAsync(_metrics.FirstOrDefault(metric => CardioHistory.Points(_workouts, metric).Count > 0, CardioMetric.HeartRate));
    }

    /// <inheritdoc/>
    public override void Deactivate()
    {
        _heartRateRead?.Cancel();
    }

    /// <inheritdoc/>
    protected override string ValueText(decimal value)
    {
        decimal shown = InDisplayUnit(value);
        bool isMiles = _unit == DistanceUnit.Miles;
        return _metric switch
        {
            CardioMetric.Pace => Context.Formatter.Format(isMiles ? TextKey.PACE_MILES : TextKey.PACE_KILOMETRES, TickText((double)shown)),
            CardioMetric.Distance => Context.Formatter.Format(isMiles ? TextKey.DISTANCE_MILES : TextKey.DISTANCE_KILOMETRES, Context.Formatter.Number(shown)),
            CardioMetric.Time => TickText((double)shown),
            CardioMetric.HeartRate => Context.Formatter.Format(TextKey.HEART_RATE_BPM, TickText((double)shown)),
            _ => throw new InvalidOperationException("The metric is not a defined value."),
        };
    }

    /// <inheritdoc/>
    protected override decimal InDisplayUnit(decimal value)
    {
        decimal kilometres = _unit == DistanceUnit.Miles ? KILOMETRES_PER_MILE : 1m;
        return _metric switch
        {
            CardioMetric.Pace => value * kilometres,
            CardioMetric.Distance => value / METRES_PER_KILOMETRE / kilometres,
            CardioMetric.Time or CardioMetric.HeartRate => value,
            _ => throw new InvalidOperationException("The metric is not a defined value."),
        };
    }

    /// <inheritdoc/>
    protected override IReadOnlyList<double> Ticks(double low, double high)
    {
        return _metric switch
        {
            // A faster pace is a lower value. It is higher on the chart, so a line that rises is progress.
            CardioMetric.Pace => [.. ChartScale.TimeTicks(low, high).Reverse()],
            CardioMetric.Time => ChartScale.TimeTicks(low, high),
            CardioMetric.Distance or CardioMetric.HeartRate => ChartScale.Ticks(low, high),
            _ => throw new InvalidOperationException("The metric is not a defined value."),
        };
    }

    /// <inheritdoc/>
    protected override string TickText(double tick)
    {
        int whole = Whole((decimal)tick);
        return _metric is CardioMetric.Pace or CardioMetric.Time ? Context.Formatter.Duration(TimeSpan.FromSeconds(whole)) : Context.Formatter.Count(whole);
    }

    private async Task SelectAsync(CardioMetric metric)
    {
        _metric = metric;
        Status = null;
        int index = _metrics.ToList().IndexOf(metric);
        if (metric == CardioMetric.HeartRate && !_hasHeartRate)
        {
            ShowNoTrend(index, TextKey.CARDIO_LOADING);
            bool isRead = await ReadHeartRateAsync().ConfigureAwait(true);
            if (_metric != metric)
            {
                // The user chose another metric during the read. Its trend stays.
                return;
            }

            if (!isRead)
            {
                ShowNoTrend(index, textKey: null);
                Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
                return;
            }
        }

        IReadOnlyList<ExercisePoint> points = CardioHistory.Points(_workouts, metric);
        if (metric == CardioMetric.HeartRate)
        {
            ShowTrend(index, points, TextKey.CARDIO_FIRST, points.Count > 0 ? points[0] : null);
            return;
        }

        ShowTrend(index, points, TextKey.EXERCISE_BEST, CardioHistory.Best(points, metric));
    }

    /// <summary>
    /// Reads the workouts again with their heart rate. The sensor writes about one entry each second, so with many long
    /// workouts this takes seconds. Only a choice of the heart rate starts it, and leaving the page stops it.
    /// </summary>
    /// <returns>True when the page has the heart rate.</returns>
    private async Task<bool> ReadHeartRateAsync()
    {
        using CancellationTokenSource read = new();
        _heartRateRead = read;
        try
        {
            _workouts = await Context.Services.Sessions.Progress.ReadCardioAsync(_type, read.Token).ConfigureAwait(true);
            _hasHeartRate = true;
        }
        catch (Exception exception) when (exception is WorkoutStoreException or OperationCanceledException)
        {
            return false;
        }
        finally
        {
            _heartRateRead = null;
        }

        return true;
    }

    private static string NameKey(CardioMetric metric)
    {
        return metric switch
        {
            CardioMetric.Pace => TextKey.METRIC_PACE,
            CardioMetric.Distance => TextKey.METRIC_DISTANCE,
            CardioMetric.Time => TextKey.METRIC_TIME,
            CardioMetric.HeartRate => TextKey.METRIC_HEART_RATE,
            _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, message: null),
        };
    }
}

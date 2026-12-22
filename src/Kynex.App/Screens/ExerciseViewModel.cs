using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.App.Views;
using Kynex.Core.Progress;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The page of a strength exercise (R11): one metric at a time over all completed workouts, with its latest and its best
/// value, and the best weight for each rep count. Each value comes from the stored sets when the page shows.
/// </summary>
internal sealed class ExerciseViewModel : Screen
{
    private readonly ExerciseSnapshot _exercise;
    private IReadOnlyList<ExerciseSet> _sets = [];
    private WeightUnit _unit = WeightUnit.Kilograms;
    private ExerciseMetric _metric;

    /// <summary>Initializes a new instance of the <see cref="ExerciseViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="exercise">The exercise as a workout recorded it.</param>
    public ExerciseViewModel(ScreenContext context, ExerciseSnapshot exercise)
        : base(context)
    {
        _exercise = exercise;
        TitleText = context.Formatter.ExerciseName(exercise);
        BackCommand = CreateBackCommand();
        IReadOnlyList<ExerciseMetric> metrics = ExerciseHistory.MetricsOf(exercise.Form);
        _metric = metrics[0];
        Metrics = [.. metrics.Select(metric => new MetricChoice(metric, context.Formatter.Format(NameKey(metric)), Select))];
        RecordsTitle = context.Formatter.Format(exercise.Form == MeasurementForm.AssistedReps ? TextKey.EXERCISE_RECORDS_ASSISTED : TextKey.EXERCISE_RECORDS);
    }

    /// <summary>Gets the name of the exercise.</summary>
    public string TitleText { get; }

    /// <summary>Gets the command that goes back to the workout.</summary>
    public AsyncCommand BackCommand { get; }

    /// <summary>Gets the metrics of the exercise. One is selected.</summary>
    public IReadOnlyList<MetricChoice> Metrics { get; }

    /// <summary>Gets the latest and the best value of the metric, each with its date.</summary>
    public ObservableCollection<DetailLine> Values { get; } = [];

    /// <summary>Gets the chart of the metric, or null when no workout has a value for it.</summary>
    public ExerciseChartData? Chart
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the name of the chart for a screen reader.</summary>
    public string ChartName
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets a value indicating whether the metric has a value to show.</summary>
    public bool HasChart
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the text that says how the metric is made, or an empty text.</summary>
    public string HintText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets a value indicating whether the metric has a hint.</summary>
    public bool HasHint
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the heading of the records.</summary>
    public string RecordsTitle { get; }

    /// <summary>Gets the best weight for each rep count, the lowest count first.</summary>
    public ObservableCollection<DetailLine> Records { get; } = [];

    /// <summary>Gets a value indicating whether the exercise has a record.</summary>
    public bool HasRecords
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets a value indicating whether the page has sets to show.</summary>
    public bool HasSets
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets a value indicating whether no completed workout has a working set of the exercise.</summary>
    public bool IsEmpty
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        Task<DisplayUnits> unitsRead = Context.Services.Settings.GetDisplayUnitsAsync(ScreenContext.NoCancel);
        Task<IReadOnlyList<ExerciseSet>> setsRead = Context.Services.Sessions.Progress.ReadExerciseAsync(_exercise, ScreenContext.NoCancel);
        try
        {
            await Task.WhenAll(unitsRead, setsRead).ConfigureAwait(true);
            _unit = (await unitsRead.ConfigureAwait(true)).Weight;
            _sets = await setsRead.ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return;
        }

        Status = null;
        HasSets = _sets.Count > 0;
        IsEmpty = _sets.Count == 0;
        ShowRecords();
        Select(_metric);
    }

    private void Select(ExerciseMetric metric)
    {
        _metric = metric;
        foreach (MetricChoice choice in Metrics)
        {
            choice.Update(metric);
        }

        IReadOnlyList<ExercisePoint> points = ExerciseHistory.Points(_sets, metric);
        HintText = Hint(metric);
        HasHint = HintText.Length > 0;
        Values.Clear();
        Chart = points.Count > 0 ? ToChart(points) : null;
        HasChart = Chart is not null;
        if (ExerciseHistory.Best(points, metric) is not { } best)
        {
            ChartName = string.Empty;
            return;
        }

        ExercisePoint latest = points[^1];
        Values.Add(new DetailLine(Context.Formatter.Format(TextKey.EXERCISE_LATEST, Date(latest.StartedAt, latest.UtcOffset)), ValueText(latest.Value)));
        Values.Add(new DetailLine(Context.Formatter.Format(TextKey.EXERCISE_BEST, Date(best.StartedAt, best.UtcOffset)), ValueText(best.Value)));
        ChartName = Context.Formatter.Format(
            TextKey.EXERCISE_CHART,
            Context.Formatter.Format(NameKey(metric)),
            Date(points[0].StartedAt, points[0].UtcOffset),
            Date(latest.StartedAt, latest.UtcOffset));
    }

    private void ShowRecords()
    {
        Records.Clear();
        foreach (ExerciseSet record in ExerciseHistory.Records(_sets))
        {
            int count = record.Measurement.Repetitions!.Count;
            Records.Add(new DetailLine(
                Context.Formatter.Format(count == 1 ? TextKey.EXERCISE_RECORD_ONE : TextKey.EXERCISE_RECORD, Context.Formatter.Count(count), Date(record.StartedAt, record.UtcOffset)),
                Context.Formatter.Weight(record.Measurement.Weight, _unit)));
        }

        HasRecords = Records.Count > 0;
    }

    private ExerciseChartData ToChart(IReadOnlyList<ExercisePoint> points)
    {
        ExerciseChartPoint[] shown = [.. points.Select(point => new ExerciseChartPoint(point.StartedAt, (double)InDisplayUnit(point.Value)))];
        IReadOnlyList<double> ticks = ChartScale.Ticks(shown.Min(static point => point.Value), shown.Max(static point => point.Value));
        ExercisePoint first = points[0];
        ExercisePoint last = points[^1];
        List<ChartLabel> dates = [new(first.StartedAt, Date(first.StartedAt, first.UtcOffset))];
        if (points.Count > 1)
        {
            dates.Add(new ChartLabel(last.StartedAt, Date(last.StartedAt, last.UtcOffset)));
        }

        return new ExerciseChartData(shown, [.. ticks.Select(tick => new ExerciseChartTick(tick, TickText(tick)))], dates);
    }

    /// <summary>Shows a value of the selected metric with its unit. The estimate has one decimal, because more would look measured.</summary>
    /// <param name="value">The value in the canonical unit.</param>
    /// <returns>For example "122.5 kg", "8 reps" or "1:30".</returns>
    /// <exception cref="InvalidOperationException">The metric is not a defined value.</exception>
    private string ValueText(decimal value)
    {
        decimal shown = InDisplayUnit(value);
        return _metric switch
        {
            ExerciseMetric.EstimatedOneRepMax => WeightText(Context.Formatter.Number(decimal.Round(shown, 1, MidpointRounding.AwayFromZero))),
            ExerciseMetric.TopWeight or ExerciseMetric.LeastAssistance => WeightText(Context.Formatter.Number(shown)),
            ExerciseMetric.Volume => WeightText(Context.Formatter.Count(Whole(shown))),
            ExerciseMetric.MostRepetitions or ExerciseMetric.TotalRepetitions => Context.Formatter.Format(value == 1m ? TextKey.SET_REPS_ONE : TextKey.SET_REPS, Context.Formatter.Count(Whole(shown))),
            ExerciseMetric.LongestDuration or ExerciseMetric.TotalDuration => Context.Formatter.Duration(TimeSpan.FromSeconds(Whole(shown))),
            _ => throw new InvalidOperationException("The metric is not a defined value."),
        };
    }

    private string TickText(double tick)
    {
        return _metric is ExerciseMetric.LongestDuration or ExerciseMetric.TotalDuration
            ? Context.Formatter.Duration(TimeSpan.FromSeconds(tick))
            : Context.Formatter.Count((int)Math.Round(tick, MidpointRounding.AwayFromZero));
    }

    private string WeightText(string number)
    {
        return Context.Formatter.Format(_unit == WeightUnit.Pounds ? TextKey.WEIGHT_POUNDS : TextKey.WEIGHT_KILOGRAMS, number);
    }

    private decimal InDisplayUnit(decimal value)
    {
        bool isWeight = _metric is ExerciseMetric.EstimatedOneRepMax or ExerciseMetric.TopWeight or ExerciseMetric.Volume or ExerciseMetric.LeastAssistance;
        return isWeight && _unit == WeightUnit.Pounds ? Weight.ToPounds(value) : value;
    }

    private string Hint(ExerciseMetric metric)
    {
        return metric switch
        {
            ExerciseMetric.EstimatedOneRepMax => Context.Formatter.Format(TextKey.EXERCISE_HINT_ESTIMATE, Context.Formatter.Count(ExerciseHistory.MaximumEstimateRepetitions)),
            ExerciseMetric.Volume => Context.Formatter.Format(TextKey.EXERCISE_HINT_VOLUME),
            ExerciseMetric.TopWeight or ExerciseMetric.LeastAssistance or ExerciseMetric.MostRepetitions or ExerciseMetric.TotalRepetitions
                or ExerciseMetric.LongestDuration or ExerciseMetric.TotalDuration => string.Empty,
            _ => throw new InvalidOperationException("The metric is not a defined value."),
        };
    }

    /// <summary>Shows the local date of the start of a workout, in its stored offset, else in the zone of the device.</summary>
    /// <param name="startedAt">The start.</param>
    /// <param name="offset">The stored offset, or null.</param>
    /// <returns>For example "5 Dec".</returns>
    private string Date(DateTimeOffset startedAt, TimeSpan? offset)
    {
        DateTimeOffset local = offset is { } stored ? startedAt.ToOffset(stored) : TimeZoneInfo.ConvertTime(startedAt, Context.TimeZone);
        return Context.Formatter.ShortDate(DateOnly.FromDateTime(local.DateTime), SessionText.Today(Context));
    }

    private static int Whole(decimal value)
    {
        return (int)decimal.Round(value, MidpointRounding.AwayFromZero);
    }

    private static string NameKey(ExerciseMetric metric)
    {
        return metric switch
        {
            ExerciseMetric.EstimatedOneRepMax => TextKey.METRIC_ESTIMATED_ONE_REP_MAX,
            ExerciseMetric.TopWeight => TextKey.METRIC_TOP_WEIGHT,
            ExerciseMetric.Volume => TextKey.METRIC_VOLUME,
            ExerciseMetric.LeastAssistance => TextKey.METRIC_LEAST_ASSISTANCE,
            ExerciseMetric.MostRepetitions => TextKey.METRIC_MOST_REPETITIONS,
            ExerciseMetric.TotalRepetitions => TextKey.METRIC_TOTAL_REPETITIONS,
            ExerciseMetric.LongestDuration => TextKey.METRIC_LONGEST_DURATION,
            ExerciseMetric.TotalDuration => TextKey.METRIC_TOTAL_DURATION,
            _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, message: null),
        };
    }
}

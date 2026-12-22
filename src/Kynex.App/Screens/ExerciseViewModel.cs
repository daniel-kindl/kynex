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
internal sealed class ExerciseViewModel : TrendViewModel
{
    private readonly ExerciseSnapshot _exercise;
    private readonly IReadOnlyList<ExerciseMetric> _metrics;
    private IReadOnlyList<ExerciseSet> _sets = [];
    private WeightUnit _unit = WeightUnit.Kilograms;
    private ExerciseMetric _metric;

    /// <summary>Initializes a new instance of the <see cref="ExerciseViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="exercise">The exercise as a workout recorded it.</param>
    public ExerciseViewModel(ScreenContext context, ExerciseSnapshot exercise)
        : base(context, TextKey.EXERCISE_NO_VALUE)
    {
        _exercise = exercise;
        TitleText = context.Formatter.ExerciseName(exercise);
        BackCommand = CreateBackCommand();
        _metrics = ExerciseHistory.MetricsOf(exercise.Form);
        _metric = _metrics[0];
        Metrics = [.. _metrics.Select(metric => new MetricChoice(context.Formatter.Format(NameKey(metric)), () =>
        {
            Select(metric);
            return Task.CompletedTask;
        }))];
        RecordsTitle = context.Formatter.Format(exercise.Form == MeasurementForm.AssistedReps ? TextKey.EXERCISE_RECORDS_ASSISTED : TextKey.EXERCISE_RECORDS);
    }

    /// <summary>Gets the name of the exercise.</summary>
    public string TitleText { get; }

    /// <summary>Gets the command that goes back to the workout.</summary>
    public AsyncCommand BackCommand { get; }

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
        IReadOnlyList<ExercisePoint> points = ExerciseHistory.Points(_sets, metric);
        ShowTrend(_metrics.ToList().IndexOf(metric), points, TextKey.EXERCISE_BEST, ExerciseHistory.Best(points, metric));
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

    /// <summary>Shows a value of the selected metric with its unit. The estimate has one decimal, because more would look measured.</summary>
    /// <param name="value">The value in the canonical unit.</param>
    /// <returns>For example "122.5 kg", "8 reps" or "1:30".</returns>
    /// <exception cref="InvalidOperationException">The metric is not a defined value.</exception>
    protected override string ValueText(decimal value)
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

    /// <inheritdoc/>
    protected override IReadOnlyList<double> Ticks(double low, double high)
    {
        return ChartScale.Ticks(low, high);
    }

    /// <inheritdoc/>
    protected override string TickText(double tick)
    {
        return _metric is ExerciseMetric.LongestDuration or ExerciseMetric.TotalDuration
            ? Context.Formatter.Duration(TimeSpan.FromSeconds(tick))
            : Context.Formatter.Count((int)Math.Round(tick, MidpointRounding.AwayFromZero));
    }

    private string WeightText(string number)
    {
        return Context.Formatter.Format(_unit == WeightUnit.Pounds ? TextKey.WEIGHT_POUNDS : TextKey.WEIGHT_KILOGRAMS, number);
    }

    /// <inheritdoc/>
    protected override decimal InDisplayUnit(decimal value)
    {
        bool isWeight = _metric is ExerciseMetric.EstimatedOneRepMax or ExerciseMetric.TopWeight or ExerciseMetric.Volume or ExerciseMetric.LeastAssistance;
        return isWeight && _unit == WeightUnit.Pounds ? Weight.ToPounds(value) : value;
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

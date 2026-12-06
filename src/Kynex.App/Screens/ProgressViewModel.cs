using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Progress;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The Progress tab (STR-001, HR-001): the strength and cardio trends of a period, the personal records, the volume by
/// muscle group and the time in heart rate zones. Each value comes from the stored workouts and their corrections at
/// each read. Each chart has a unit, a cue for a missing value and a text summary.
/// </summary>
internal sealed class ProgressViewModel : Screen
{
    private static readonly int?[] s_periodDays = [28, 84, null];

    private IReadOnlyList<WorkoutProgress> _all = [];
    private DisplayUnits _units = DisplayUnits.Default;
    private int _period;
    private ExerciseKey? _exercise;
    private CardioType? _cardioType;
    private CardioSeries _series;

    /// <summary>Initializes a new instance of the <see cref="ProgressViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public ProgressViewModel(ScreenContext context)
        : base(context)
    {
        string[] periods = [TextKey.PERIOD_FOUR_WEEKS, TextKey.PERIOD_TWELVE_WEEKS, TextKey.PERIOD_ALL];
        for (int index = 0; index < periods.Length; index++)
        {
            int period = index;
            Periods.Add(new ProgressChoice(context.Formatter.Format(periods[index]), () => SelectAsync(() => _period = period)));
        }

        string[] series = [TextKey.SERIES_TIME, TextKey.SERIES_DISTANCE, TextKey.SERIES_AVERAGE_HEART_RATE];
        for (int index = 0; index < series.Length; index++)
        {
            CardioSeries value = (CardioSeries)index;
            CardioSeries.Add(new ProgressChoice(context.Formatter.Format(series[index]), () => SelectAsync(() => _series = value)));
        }

        StrengthChart = new ProgressChart(context.Formatter);
        CardioChart = new ProgressChart(context.Formatter);
        EditZonesCommand = new AsyncCommand(context.Navigator.ShowZonesAsync);
    }

    /// <inheritdoc/>
    public override bool IsTopLevel => true;

    /// <summary>Gets the period choices: 4 weeks, 12 weeks and all.</summary>
    public ObservableCollection<ProgressChoice> Periods { get; } = [];

    /// <summary>Gets a value indicating whether the period has no completed workout.</summary>
    public bool IsEmpty
    {
        get;
        private set => SetProperty(ref field, value);
    } = true;

    /// <summary>Gets the number of workouts and the volume of the period.</summary>
    public string SummaryText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets a value indicating whether the period has a working set.</summary>
    public bool HasStrength
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the exercises with a working set in the period, by name.</summary>
    public ObservableCollection<ProgressChoice> Exercises { get; } = [];

    /// <summary>Gets the trend of the selected exercise.</summary>
    public ProgressChart StrengthChart { get; }

    /// <summary>Gets the personal records of the selected exercise in the period.</summary>
    public ObservableCollection<DetailLine> Records { get; } = [];

    /// <summary>Gets the volume of each muscle group in the period.</summary>
    public ObservableCollection<DetailLine> Muscles { get; } = [];

    /// <summary>Gets a value indicating whether the period has a cardio block.</summary>
    public bool HasCardio
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the cardio types of the period.</summary>
    public ObservableCollection<ProgressChoice> CardioTypes { get; } = [];

    /// <summary>Gets the cardio values: time, distance and average heart rate.</summary>
    public ObservableCollection<ProgressChoice> CardioSeries { get; } = [];

    /// <summary>Gets the trend of the selected cardio type and value.</summary>
    public ProgressChart CardioChart { get; }

    /// <summary>Gets the newest value and the value before it.</summary>
    public string ComparisonText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets a value indicating whether two workouts have a value to compare.</summary>
    public bool HasComparison
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the time in each zone in the period, and the time outside the zones.</summary>
    public ObservableCollection<DetailLine> ZoneTotals { get; } = [];

    /// <summary>Gets a value indicating whether a workout of the period has zone times.</summary>
    public bool HasZoneTotals
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the number of workouts with zone times, of all workouts in the period.</summary>
    public string ZoneCoverageText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the command that opens the zone settings.</summary>
    public AsyncCommand EditZonesCommand { get; }

    /// <inheritdoc/>
    public override async Task ActivateAsync()
    {
        try
        {
            _units = await Context.Services.Settings.GetDisplayUnitsAsync(ScreenContext.NoCancel).ConfigureAwait(true);
            _all = await Context.Services.Sessions.Progress.ListAsync(ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return;
        }

        Status = null;
        Refresh();
    }

    private Task SelectAsync(Action select)
    {
        select();
        Refresh();
        return Task.CompletedTask;
    }

    private void Refresh()
    {
        DateTimeOffset now = Context.Services.Clock.GetUtcNow();
        int? days = s_periodDays[_period];
        List<WorkoutProgress> workouts = [.. _all
            .Where(workout => days is null || SessionText.StartedAt(workout.Session) >= now.AddDays(-days.Value))
            .OrderBy(static workout => SessionText.StartedAt(workout.Session))
            .ThenBy(static workout => workout.Session.Id)];
        List<WorkoutSession> sessions = [.. workouts.Select(static workout => workout.Session)];
        for (int index = 0; index < Periods.Count; index++)
        {
            Periods[index].IsSelected = index == _period;
        }

        StrengthVolume volume = StrengthMetrics.Volume(sessions);
        IsEmpty = workouts.Count == 0;
        SummaryText = Context.Formatter.Format(TextKey.PROGRESS_SUMMARY, Context.Formatter.Count(workouts.Count), StrengthProgress.Volume(Context, volume.Total, _units.Weight));
        RefreshStrength(sessions, volume);
        RefreshCardio(workouts);
        RefreshZones(workouts);
    }

    private void RefreshStrength(List<WorkoutSession> sessions, StrengthVolume volume)
    {
        List<ExerciseSnapshot> exercises = [.. StrengthMetrics.Exercises(sessions)
            .OrderBy(Context.Formatter.ExerciseName, Comparer<string>.Create(Context.Formatter.CompareNames))];
        if (_exercise is null || !exercises.Exists(exercise => ExerciseKey.Of(exercise) == _exercise))
        {
            _exercise = NewestExercise(sessions);
        }

        Exercises.Clear();
        foreach (ExerciseSnapshot exercise in exercises)
        {
            ExerciseKey key = ExerciseKey.Of(exercise);
            Exercises.Add(new ProgressChoice(Context.Formatter.ExerciseName(exercise), () => SelectAsync(() => _exercise = key)) { IsSelected = key == _exercise });
        }

        HasStrength = exercises.Count > 0;
        Records.Clear();
        Muscles.Clear();
        foreach (DetailLine line in StrengthProgress.Muscles(Context, volume, _units.Weight))
        {
            Muscles.Add(line);
        }

        if (exercises.Find(exercise => ExerciseKey.Of(exercise) == _exercise) is not { } selected)
        {
            StrengthChart.Show(string.Empty, [], Context.Formatter.Number);
            return;
        }

        StrengthProgress.ShowTrend(Context, StrengthChart, sessions, selected, _units.Weight);
        foreach (DetailLine line in StrengthProgress.Records(Context, sessions, selected, _units.Weight))
        {
            Records.Add(line);
        }
    }

    private static ExerciseKey? NewestExercise(List<WorkoutSession> sessions)
    {
        return sessions
            .AsEnumerable()
            .Reverse()
            .SelectMany(static session => session.Activities)
            .Where(static activity => activity.Exercise is not null && activity.Sets.Any(static set => !set.IsWarmup))
            .Select(static activity => ExerciseKey.Of(activity.Exercise!))
            .FirstOrDefault();
    }

    private void RefreshCardio(List<WorkoutProgress> workouts)
    {
        IReadOnlyList<CardioType> types = CardioProgress.Types(workouts);
        if (_cardioType is not { } current || !types.Contains(current))
        {
            _cardioType = types.Count > 0 ? types[0] : null;
        }

        CardioTypes.Clear();
        foreach (CardioType type in types.Order())
        {
            CardioTypes.Add(new ProgressChoice(CardioNames.Of(Context.Formatter, type), () => SelectAsync(() => _cardioType = type)) { IsSelected = type == _cardioType });
        }

        for (int index = 0; index < CardioSeries.Count; index++)
        {
            CardioSeries[index].IsSelected = index == (int)_series;
        }

        HasCardio = _cardioType is not null;
        IReadOnlyList<ChartPoint> points = _cardioType is { } selected
            ? CardioProgress.Show(Context, CardioChart, workouts, selected, _series, _units.Distance)
            : [];
        List<decimal> values = [.. points.Where(static point => point.Value is not null).Select(static point => point.Value!.Value)];
        HasComparison = values.Count >= 2;
        ComparisonText = HasComparison
            ? Context.Formatter.Format(
                TextKey.PROGRESS_COMPARISON,
                CardioProgress.Format(Context, _series, values[^1], _units.Distance),
                CardioProgress.Format(Context, _series, values[^2], _units.Distance))
            : string.Empty;
    }

    private void RefreshZones(List<WorkoutProgress> workouts)
    {
        List<ZoneTimes> calculated = [.. workouts.Select(static workout => workout.HeartRate.Zones).Where(static zones => zones.State == ZoneState.Calculated)];
        ZoneTotals.Clear();
        HasZoneTotals = calculated.Count > 0;
        ZoneCoverageText = Context.Formatter.Format(TextKey.PROGRESS_ZONE_COVERAGE, Context.Formatter.Count(calculated.Count), Context.Formatter.Count(workouts.Count));
        if (!HasZoneTotals)
        {
            return;
        }

        for (int index = 0; index < ZoneSettings.ZoneCount; index++)
        {
            TimeSpan total = calculated.Aggregate(TimeSpan.Zero, (sum, zones) => sum + zones.Durations[index]);
            ZoneTotals.Add(new DetailLine(Context.Formatter.Format(TextKey.ZONE_NAME, Context.Formatter.Count(index + 1)), Context.Formatter.Duration(total)));
        }

        TimeSpan outside = calculated.Aggregate(TimeSpan.Zero, static (sum, zones) => sum + zones.OutOfRange);
        ZoneTotals.Add(new DetailLine(Context.Formatter.Format(TextKey.DETAIL_OUT_OF_RANGE), Context.Formatter.Duration(outside)));
    }
}

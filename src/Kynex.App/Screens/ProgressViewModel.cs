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
/// each read. Each chart has a unit, a cue for a missing value and a text summary. The screen reads only the workouts
/// of the period with their heart rate, and for the records the workouts of the selected exercise (AC-039). A choice
/// that needs other workouts reads again, and only the newest read shows.
/// </summary>
internal sealed class ProgressViewModel : Screen
{
    private const int NEWEST_EXERCISES = 5;
    private static readonly int?[] s_periodDays = [28, 84, null];

    private IReadOnlyList<WorkoutProgress> _workouts = [];
    private int _periodReads;
    private int _exerciseReads;
    private DisplayUnits _units = DisplayUnits.Default;
    private int _period;
    private ExerciseKey? _exercise;
    private CardioType? _cardioType;
    private CardioSeries _series;
    private bool _showsEachExercise;
    private IReadOnlyList<ProgressChoice> _addedExercises = [];
    private readonly MuscleProgress _muscles;

    /// <summary>Initializes a new instance of the <see cref="ProgressViewModel"/> class.</summary>
    /// <param name="context">The screen context.</param>
    public ProgressViewModel(ScreenContext context)
        : base(context)
    {
        string[] periods = [TextKey.PERIOD_FOUR_WEEKS, TextKey.PERIOD_TWELVE_WEEKS, TextKey.PERIOD_ALL];
        for (int index = 0; index < periods.Length; index++)
        {
            int period = index;
            Periods.Add(new ProgressChoice(nameof(Periods), context.Formatter.Format(periods[index]), () => ReadPeriodAsync(period)) { Key = period });
        }

        string[] series = [TextKey.SERIES_TIME, TextKey.SERIES_DISTANCE, TextKey.SERIES_AVERAGE_HEART_RATE];
        for (int index = 0; index < series.Length; index++)
        {
            CardioSeries value = (CardioSeries)index;
            CardioSeries.Add(new ProgressChoice(nameof(CardioSeries), context.Formatter.Format(series[index]), () => SelectAsync(() => _series = value)) { Key = value });
        }

        StrengthChart = new ProgressChart(context.Formatter);
        CardioChart = new ProgressChart(context.Formatter);
        _muscles = new MuscleProgress(context, SelectAsync);
        EditZonesCommand = new AsyncCommand(context.Navigator.ShowZonesAsync);
        MoreExercisesCommand = new RelayCommand(ShowEachExercise);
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

    /// <summary>Gets the number of completed workouts in the period.</summary>
    public string WorkoutCountText
    {
        get;
        private set => SetProperty(ref field, value);
    } = string.Empty;

    /// <summary>Gets the volume of the working sets in the period, with the unit.</summary>
    public string VolumeText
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

    /// <summary>
    /// Gets a value indicating whether the period has more exercises than <see cref="Exercises"/> shows. Without the
    /// More choice, Progress shows the five exercises of the newest workouts and the selected exercise (AC-039).
    /// </summary>
    public bool HasMoreExercises
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>
    /// Gets the choice that the view moves the keyboard focus to: after More, the first exercise that was not shown. The
    /// view moves the focus once for each change of the value.
    /// </summary>
    public ProgressChoice? FocusChoice
    {
        get;
        private set => SetProperty(ref field, value);
    }

    /// <summary>Gets the command that shows each exercise of the period.</summary>
    public RelayCommand MoreExercisesCommand { get; }

    /// <summary>Gets the trend of the selected exercise.</summary>
    public ProgressChart StrengthChart { get; }

    /// <summary>Gets the personal records of the selected exercise in all completed workouts, each with its date.</summary>
    public ObservableCollection<DetailLine> Records { get; } = [];

    /// <summary>Gets the volume of each muscle group in the period.</summary>
    public ObservableCollection<DetailLine> Muscles => _muscles.Lines;

    /// <summary>Gets the muscle groups with volume in the period, the largest share first.</summary>
    public ObservableCollection<ProgressChoice> MuscleGroups => _muscles.Groups;

    /// <summary>Gets the volume trend of the selected muscle group.</summary>
    public ProgressChart MuscleChart => _muscles.Chart;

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
        }
        catch (WorkoutStoreException)
        {
            Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            return;
        }

        await ReadPeriodAsync(_period).ConfigureAwait(true);
    }

    private Task SelectAsync(Action select)
    {
        select();
        Refresh();
        return Task.CompletedTask;
    }

    private Task SelectExerciseAsync(ExerciseKey exercise)
    {
        // The records of the old exercise do not stay on the screen while the read of the new records runs.
        if (exercise != _exercise)
        {
            Records.Clear();
        }

        _exercise = exercise;
        Refresh();
        return ReadRecordsAsync();
    }

    /// <summary>
    /// Reads the workouts of a period and shows them, then the records of the selected exercise. After a failed read the
    /// shown period stays.
    /// </summary>
    /// <param name="period">The index of the period in <see cref="Periods"/>.</param>
    private async Task ReadPeriodAsync(int period)
    {
        int read = ++_periodReads;
        DateTimeOffset now = Context.Services.Clock.GetUtcNow();
        IReadOnlyList<WorkoutProgress> workouts;
        try
        {
            workouts = s_periodDays[period] is { } days
                ? await Context.Services.Sessions.Progress.ListAsync(now.AddDays(-days), ScreenContext.NoCancel).ConfigureAwait(true)
                : await Context.Services.Sessions.Progress.ListAsync(ScreenContext.NoCancel).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            if (read == _periodReads)
            {
                Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
            }

            return;
        }

        if (read != _periodReads)
        {
            return;
        }

        Status = null;
        _showsEachExercise &= period == _period;
        _period = period;
        _workouts = workouts;
        Refresh();
        await ReadRecordsAsync().ConfigureAwait(true);
    }

    /// <summary>Reads the records of the selected exercise from all its workouts and shows them (AC-008).</summary>
    private async Task ReadRecordsAsync()
    {
        int read = ++_exerciseReads;
        ExerciseSnapshot? selected = SelectedExercise();
        IReadOnlyList<StrengthRecord> records = [];
        if (selected is not null)
        {
            try
            {
                records = await Context.Services.Sessions.Progress.ListRecordsAsync(selected, ScreenContext.NoCancel).ConfigureAwait(true);
            }
            catch (WorkoutStoreException)
            {
                if (read == _exerciseReads)
                {
                    Records.Clear();
                    Status = Context.Formatter.Format(TextKey.STATUS_READ_FAILED);
                }

                return;
            }
        }

        if (read != _exerciseReads)
        {
            return;
        }

        Status = null;
        Records.Clear();
        foreach (DetailLine line in StrengthProgress.Records(Context, records, _units.Weight))
        {
            Records.Add(line);
        }
    }

    private ExerciseSnapshot? SelectedExercise()
    {
        return _exercise is { } key
            ? _workouts.SelectMany(static workout => workout.Session.Activities).Select(static activity => activity.Exercise).FirstOrDefault(exercise => exercise is not null && ExerciseKey.Of(exercise) == key)
            : null;
    }

    private void Refresh()
    {
        DateTimeOffset now = Context.Services.Clock.GetUtcNow();
        int? days = s_periodDays[_period];
        List<WorkoutProgress> workouts = [.. _workouts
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
        WorkoutCountText = Context.Formatter.Count(workouts.Count);
        VolumeText = StrengthProgress.Volume(Context, volume.Total, _units.Weight);
        SummaryText = Context.Formatter.Format(TextKey.PROGRESS_SUMMARY, WorkoutCountText, VolumeText);
        RefreshStrength(sessions);
        _muscles.Show(sessions, volume, _units.Weight);
        RefreshCardio(workouts);
        RefreshZones(workouts);
    }

    private void RefreshStrength(List<WorkoutSession> sessions)
    {
        List<ExerciseSnapshot> exercises = [.. StrengthMetrics.Exercises(sessions)
            .OrderBy(Context.Formatter.ExerciseName, Comparer<string>.Create(Context.Formatter.CompareNames))];
        if (_exercise is null || !exercises.Exists(exercise => ExerciseKey.Of(exercise) == _exercise))
        {
            _exercise = NewestExercise(sessions);
        }

        List<ExerciseSnapshot> shown = _showsEachExercise ? exercises : ShownExercises(sessions, exercises);
        HasMoreExercises = shown.Count < exercises.Count;
        _addedExercises = ProgressChoice.Update(Exercises, [.. shown.Select(ExerciseChoice)]);

        HasStrength = exercises.Count > 0;
        if (exercises.Find(exercise => ExerciseKey.Of(exercise) == _exercise) is not { } selected)
        {
            StrengthChart.Show(string.Empty, [], Context.Formatter.Number);
            return;
        }

        StrengthProgress.ShowTrend(Context, StrengthChart, sessions, selected, _units.Weight);
    }

    /// <summary>Gives the exercises of the five newest workouts and the selected exercise, in the order of the list.</summary>
    /// <param name="sessions">The workouts of the period, the oldest first.</param>
    /// <param name="exercises">Each exercise of the period, in the order of the list.</param>
    /// <returns>The exercises to show.</returns>
    private List<ExerciseSnapshot> ShownExercises(List<WorkoutSession> sessions, List<ExerciseSnapshot> exercises)
    {
        HashSet<ExerciseKey> newest = [.. TrainedExercises(sessions).Distinct().Take(NEWEST_EXERCISES)];
        if (_exercise is { } selected)
        {
            _ = newest.Add(selected);
        }

        return exercises.FindAll(exercise => newest.Contains(ExerciseKey.Of(exercise)));
    }

    private void ShowEachExercise()
    {
        _showsEachExercise = true;
        Refresh();

        // The More button hides, so the focus goes to the first exercise that was not shown (AC-060).
        FocusChoice = _addedExercises.Count > 0 ? _addedExercises[0] : null;
    }

    private ProgressChoice ExerciseChoice(ExerciseSnapshot exercise)
    {
        ExerciseKey key = ExerciseKey.Of(exercise);
        return new ProgressChoice(nameof(Exercises), Context.Formatter.ExerciseName(exercise), () => SelectExerciseAsync(key)) { Key = key, IsSelected = key == _exercise };
    }

    private static IEnumerable<ExerciseKey> TrainedExercises(List<WorkoutSession> sessions)
    {
        return sessions
            .AsEnumerable()
            .Reverse()
            .SelectMany(static session => session.Activities)
            .Where(static activity => activity.Exercise is not null && activity.Sets.Any(static set => !set.IsWarmup))
            .Select(static activity => ExerciseKey.Of(activity.Exercise!));
    }

    private static ExerciseKey? NewestExercise(List<WorkoutSession> sessions)
    {
        return TrainedExercises(sessions).FirstOrDefault();
    }

    private void RefreshCardio(List<WorkoutProgress> workouts)
    {
        IReadOnlyList<CardioType> types = CardioProgress.Types(workouts);
        if (_cardioType is not { } current || !types.Contains(current))
        {
            _cardioType = types.Count > 0 ? types[0] : null;
        }

        _ = ProgressChoice.Update(CardioTypes, [.. types.Order().Select(type => new ProgressChoice(nameof(CardioTypes), CardioNames.Of(Context.Formatter, type), () => SelectAsync(() => _cardioType = type)) { Key = type, IsSelected = type == _cardioType })]);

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
        ZoneTotals.Clear();
        int calculated = ProgressZones.Count(workouts);
        HasZoneTotals = calculated > 0;
        ZoneCoverageText = Context.Formatter.Format(TextKey.PROGRESS_ZONE_COVERAGE, Context.Formatter.Count(calculated), Context.Formatter.Count(workouts.Count));
        foreach (DetailLine line in ProgressZones.Lines(Context, workouts))
        {
            ZoneTotals.Add(line);
        }
    }
}

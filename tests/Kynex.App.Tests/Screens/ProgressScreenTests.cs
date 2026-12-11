using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-008, AC-021, AC-025 and AC-064 (UI): Progress shows the strength and cardio trends of a period from the stored
/// workouts and their corrections. Each chart has a unit, a cue for a missing value and a text summary that replaces
/// the chart. An empty period shows an empty state.
/// </summary>
public sealed class ProgressScreenTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task ProgressIsATabBetweenWorkoutsAndHistoryAndBackGoesHome()
    {
        ProgressViewModel progress = await ShowProgressAsync();

        Assert.True(progress.IsTopLevel);
        Assert.Equal(Tab.Progress, _navigator.SelectedTab);
        Assert.True(Tab.Workouts < Tab.Progress && Tab.Progress < Tab.History);
        Assert.True(await _navigator.GoBackAsync());
        _ = Assert.IsType<HomeViewModel>(_navigator.Current);
    }

    [Fact]
    public async Task AnEmptyPeriodShowsTheEmptyStateAndNoChart()
    {
        ProgressViewModel progress = await ShowProgressAsync();

        Assert.True(progress.IsEmpty);
        Assert.False(progress.HasStrength);
        Assert.False(progress.HasCardio);
        Assert.Equal(["[PeriodFourWeeks]", "[PeriodTwelveWeeks]", "[PeriodAll]"], progress.Periods.Select(static period => period.Label), StringComparer.Ordinal);
        Assert.True(progress.Periods[0].IsSelected);
    }

    [Fact]
    public async Task TheStrengthTrendHasOneBarForEachWorkoutTheUnitTheRecordsAndASummary()
    {
        _ = await RecordStrengthAsync(TestWorkspace.Squat, (60m, 5, true), (100m, 5, false), (100m, 5, false));
        _workspace.Clock.Advance(TimeSpan.FromDays(2));
        _ = await RecordStrengthAsync(TestWorkspace.Squat, (110m, 5, false), (110m, 5, false));

        ProgressViewModel progress = await ShowProgressAsync();

        Assert.False(progress.IsEmpty);
        Assert.Equal("2 workouts, 2,100 kg × reps", progress.SummaryText);
        Assert.Equal(["Back squat"], progress.Exercises.Select(static exercise => exercise.Label), StringComparer.Ordinal);
        Assert.True(progress.Exercises[0].IsSelected);
        ProgressChart chart = progress.StrengthChart;
        Assert.Equal("[ChartVolumeKilograms]", chart.Title);
        Assert.Equal("1,100", chart.AxisTopText);
        Assert.Equal(
            [("12/5/2026", "1,000", false), ("12/7/2026", "1,100", false)],
            chart.Bars.Select(static bar => (bar.Label, bar.ValueText, bar.IsMissing)));
        Assert.Equal(ProgressChart.PlotHeight * 1000 / 1100, chart.Bars[0].Height, precision: 6);
        Assert.Equal(ProgressChart.PlotHeight, chart.Bars[1].Height);
        Assert.Equal("[ChartVolumeKilograms], workouts 2, lowest 1,000 on 12/5/2026, highest 1,100 on 12/7/2026, newest 1,100", chart.Summary);
        Assert.False(chart.HasMissing);
        Assert.Equal([("Heaviest for 5 reps", "110 kg × 5 on 12/7/2026")], progress.Records.Select(static line => (line.Label, line.Value)));
        Assert.Equal(
            [("[Muscle.Quadriceps]", "1,050 kg × reps (50%)"), ("[Muscle.Glutes]", "1,050 kg × reps (50%)")],
            progress.Muscles.Select(static line => (line.Label, line.Value)));
    }

    [Fact]
    public async Task ThePeriodFilterLeavesOutOlderWorkouts()
    {
        _ = await RecordStrengthAsync(TestWorkspace.Squat, (100m, 5, false));
        _workspace.Clock.Advance(TimeSpan.FromDays(40));
        _ = await RecordStrengthAsync(TestWorkspace.Bench, (80m, 5, false));
        ProgressViewModel progress = await ShowProgressAsync();
        Assert.Equal(["Bench press"], progress.Exercises.Select(static exercise => exercise.Label), StringComparer.Ordinal);

        await progress.Periods[2].SelectCommand.ExecuteAsync();

        Assert.True(progress.Periods[2].IsSelected);
        Assert.False(progress.Periods[0].IsSelected);
        Assert.Equal(["Back squat", "Bench press"], progress.Exercises.Select(static exercise => exercise.Label), StringComparer.Ordinal);
        Assert.Equal("Bench press", progress.Exercises.Single(static exercise => exercise.IsSelected).Label);
        await progress.Exercises[0].SelectCommand.ExecuteAsync();
        Assert.Equal([("12/5/2026", "500", false)], progress.StrengthChart.Bars.Select(static bar => (bar.Label, bar.ValueText, bar.IsMissing)));
    }

    [Fact]
    public async Task APersonalRecordComesFromAllWorkoutsAndNotOnlyFromThePeriod()
    {
        _ = await RecordStrengthAsync(TestWorkspace.Squat, (100m, 5, false));
        _workspace.Clock.Advance(TimeSpan.FromDays(40));
        _ = await RecordStrengthAsync(TestWorkspace.Squat, (90m, 5, false));

        ProgressViewModel progress = await ShowProgressAsync();

        Assert.True(progress.Periods[0].IsSelected);
        Assert.Equal([("1/14/2027", "450")], progress.StrengthChart.Bars.Select(static bar => (bar.Label, bar.ValueText)));
        Assert.Equal([("Heaviest for 5 reps", "100 kg × 5 on 12/5/2026")], progress.Records.Select(static line => (line.Label, line.Value)));
    }

    [Fact]
    public async Task TheMuscleTrendShowsTheVolumeOfTheSelectedMuscleGroupInEachWorkout()
    {
        _ = await RecordStrengthAsync(TestWorkspace.Squat, (100m, 5, false));
        _workspace.Clock.Advance(TimeSpan.FromDays(1));
        _ = await RecordStrengthAsync(TestWorkspace.Bench, (80m, 5, false));
        _workspace.Clock.Advance(TimeSpan.FromDays(1));
        _ = await RecordStrengthAsync(TestWorkspace.Squat, (110m, 5, false), (60m, 5, true));
        _workspace.Clock.Advance(TimeSpan.FromDays(1));
        await RecordRunAsync(metres: 5000, averageBpm: null);

        ProgressViewModel progress = await ShowProgressAsync();
        ProgressChoice quadriceps = progress.MuscleGroups.Single(static group => string.Equals(group.Label, "[Muscle.Quadriceps]", StringComparison.Ordinal));
        await quadriceps.SelectCommand.ExecuteAsync();

        Assert.True(quadriceps.IsSelected);
        Assert.Equal("[ChartMuscleKilograms]", progress.MuscleChart.Title);
        Assert.Equal(
            [("12/5/2026", "250", false), ("12/6/2026", "0", false), ("12/7/2026", "275", false)],
            progress.MuscleChart.Bars.Select(static bar => (bar.Label, bar.ValueText, bar.IsMissing)));
    }

    [Fact]
    public async Task TheAverageHeartRateSeriesUsesTheMeasuredAverageAndNotATypedValue()
    {
        Guid measured = await _workspace.FinishedWithReadingsAsync();
        await AddRunAsync(measured, metres: null, averageBpm: 120);
        _workspace.Clock.Advance(TimeSpan.FromDays(1));
        await RecordRunAsync(metres: 5000, averageBpm: 150);

        ProgressViewModel progress = await ShowProgressAsync();
        await progress.CardioSeries[2].SelectCommand.ExecuteAsync();

        Assert.Equal("[ChartHeartRate]", progress.CardioChart.Title);
        Assert.Equal(
            [("12/5/2026", "161", false), ("12/6/2026", "[ChartNoValue]", true)],
            progress.CardioChart.Bars.Select(static bar => (bar.Label, bar.ValueText, bar.IsMissing)));
    }

    [Fact]
    public async Task ATimeOfOneHourOrMoreGivesTheHourFormatToTheTitleAndToEachValue()
    {
        await TimedRunAsync(TimeSpan.FromMinutes(20));
        ProgressViewModel progress = await ShowProgressAsync();
        Assert.Equal("[ChartTime]", progress.CardioChart.Title);
        Assert.Equal(["20:00"], progress.CardioChart.Bars.Select(static bar => bar.ValueText), StringComparer.Ordinal);

        _workspace.Clock.Advance(TimeSpan.FromDays(1));
        await TimedRunAsync(TimeSpan.FromMinutes(65));
        await progress.ActivateAsync();

        Assert.Equal("[ChartTimeHours]", progress.CardioChart.Title);
        Assert.Equal(["0:20:00", "1:05:00"], progress.CardioChart.Bars.Select(static bar => bar.ValueText), StringComparer.Ordinal);
    }

    [Fact]
    public async Task ARunOfExactlyOneHourUsesTheHourFormat()
    {
        await TimedRunAsync(TimeSpan.FromHours(1));

        ProgressViewModel progress = await ShowProgressAsync();

        Assert.Equal("[ChartTimeHours]", progress.CardioChart.Title);
        Assert.Equal(["1:00:00"], progress.CardioChart.Bars.Select(static bar => bar.ValueText), StringComparer.Ordinal);
    }

    [Fact]
    public async Task ARecordForOneRepetitionUsesTheSingular()
    {
        _ = await RecordStrengthAsync(TestWorkspace.Squat, (140m, 1, false));

        ProgressViewModel progress = await ShowProgressAsync();

        Assert.Equal("Heaviest for 1 rep", progress.Records[0].Label);
    }

    [Fact]
    public async Task ALeastAssistanceRecordForOneRepetitionUsesTheSingular()
    {
        _ = await RecordStrengthAsync(BuiltInIds.Of("assisted-pull-up"), MeasurementForm.AssistedReps, (20m, 1, false));

        ProgressViewModel progress = await ShowProgressAsync();

        Assert.Contains("Least assistance for 1 rep", progress.Records.Select(static line => line.Label), StringComparer.Ordinal);
    }

    [Fact]
    public async Task PoundsShowTheVolumeAndTheRecordsInPounds()
    {
        await _workspace.Services.Settings.SetDisplayUnitsAsync(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Miles), TestWorkspace.Cancel);
        _ = await RecordStrengthAsync(TestWorkspace.Squat, (100m, 5, false));

        ProgressViewModel progress = await ShowProgressAsync();

        Assert.Equal("[ChartVolumePounds]", progress.StrengthChart.Title);
        Assert.Equal("1,102", progress.StrengthChart.Bars[0].ValueText);
        Assert.Equal("Heaviest for 5 reps", progress.Records[0].Label);
        Assert.StartsWith("220.46 lb × 5 on ", progress.Records[0].Value, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ACorrectionChangesTheTrendAndTheRecords()
    {
        Guid setId = await RecordStrengthAsync(TestWorkspace.Squat, (100m, 5, false));
        Guid sessionId = (await _workspace.Services.Sessions.ListCompletedAsync(TestWorkspace.Cancel)).Single().Id;
        ProgressViewModel progress = await ShowProgressAsync();
        Assert.Equal("500", progress.StrengthChart.Bars[0].ValueText);

        Assert.True(Weight.TryFromKilograms(120m, out Weight? weight));
        Assert.True(Repetitions.TryFromCount(5, out Repetitions? reps));
        Assert.True(SetMeasurement.TryCreate(MeasurementForm.WeightAndReps, weight, reps, duration: null, out SetMeasurement? corrected));
        Assert.Equal(SessionCommandOutcome.Applied, (await _workspace.Services.Sessions.Corrections.CorrectSetAsync(sessionId, setId, corrected, TestWorkspace.Cancel)).Outcome);
        await progress.ActivateAsync();

        Assert.Equal("600", progress.StrengthChart.Bars[0].ValueText);
        Assert.Equal("120 kg × 5 on 12/5/2026", progress.Records[0].Value);
    }

    [Fact]
    public async Task TheCardioTrendMarksAMissingValueAndComparesTheNewestWorkoutWithTheOneBefore()
    {
        await RecordRunAsync(metres: 5000, averageBpm: 150);
        _workspace.Clock.Advance(TimeSpan.FromDays(1));
        await RecordRunAsync(metres: null, averageBpm: null);
        _workspace.Clock.Advance(TimeSpan.FromDays(1));
        await RecordRunAsync(metres: 6000, averageBpm: 155);

        ProgressViewModel progress = await ShowProgressAsync();
        Assert.True(progress.HasCardio);
        Assert.Equal(["[CardioRunning]"], progress.CardioTypes.Select(static type => type.Label), StringComparer.Ordinal);
        Assert.Equal(["[SeriesTime]", "[SeriesDistance]", "[SeriesAverageHeartRate]"], progress.CardioSeries.Select(static series => series.Label), StringComparer.Ordinal);
        await progress.CardioSeries[1].SelectCommand.ExecuteAsync();

        ProgressChart chart = progress.CardioChart;
        Assert.Equal("[ChartDistanceKilometres]", chart.Title);
        Assert.Equal(
            [("12/5/2026", "5", false), ("12/6/2026", "[ChartNoValue]", true), ("12/7/2026", "6", false)],
            chart.Bars.Select(static bar => (bar.Label, bar.ValueText, bar.IsMissing)));
        Assert.Equal(0d, chart.Bars[1].Height);
        Assert.True(chart.HasMissing);
        Assert.Equal("1 workouts have no value", chart.MissingText);
        Assert.Equal("Newest 6, before 5", progress.ComparisonText);
        Assert.True(progress.HasComparison);

        await progress.CardioSeries[2].SelectCommand.ExecuteAsync();
        Assert.Equal("[ChartHeartRate]", progress.CardioChart.Title);
        Assert.All(progress.CardioChart.Bars, static bar => Assert.True(bar.IsMissing));
    }

    [Fact]
    public async Task ASeriesWithNoValueSaysSoInItsSummary()
    {
        await RecordRunAsync(metres: null, averageBpm: null);

        ProgressViewModel progress = await ShowProgressAsync();

        Assert.Equal("[ChartTime]", progress.CardioChart.Title);
        Assert.True(progress.CardioChart.Bars.Single().IsMissing);
        Assert.Equal("[ChartNoValues]", progress.CardioChart.Summary);
        Assert.False(progress.HasComparison);
    }

    [Fact]
    public async Task TheZoneTotalsAddTheZoneTimesOfThePeriodAndCountTheWorkoutsWithout()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        await _workspace.SaveMaximumAsync(200);
        _ = await _workspace.FinishedWithReadingsAsync();

        ProgressViewModel progress = await ShowProgressAsync();

        Assert.True(progress.HasZoneTotals);
        Assert.Equal(
            [("Zone 1", "0:00"), ("Zone 2", "0:00"), ("Zone 3", "0:02"), ("Zone 4", "0:05"), ("Zone 5", "0:00"), ("[DetailOutOfRange]", "0:00")],
            progress.ZoneTotals.Select(static line => (line.Label, line.Value)));
        Assert.Equal("Workouts with zone times: 1 of 2", progress.ZoneCoverageText);
    }

    [Fact]
    public async Task TheTableReplacesTheChartWithTheSameValues()
    {
        _ = await RecordStrengthAsync(TestWorkspace.Squat, (100m, 5, false));
        ProgressViewModel progress = await ShowProgressAsync();
        Assert.False(progress.StrengthChart.ShowsTable);

        progress.StrengthChart.ShowsTable = true;

        Assert.True(progress.StrengthChart.ShowsTable);
        Assert.False(progress.StrengthChart.ShowsBars);
        Assert.Equal("12/5/2026: 500", Assert.Single(progress.StrengthChart.Bars).Name);
    }

    [Fact]
    public async Task EditZonesOpensTheZoneSettings()
    {
        ProgressViewModel progress = await ShowProgressAsync();

        await progress.EditZonesCommand.ExecuteAsync();

        _ = Assert.IsType<HeartRateZonesViewModel>(_navigator.Current);
    }

    /// <summary>Records a finished workout with one activity. Each set takes 2 minutes.</summary>
    /// <param name="exerciseId">The exercise.</param>
    /// <param name="sets">The weight, the reps and the warm-up mark of each set.</param>
    /// <returns>The last set.</returns>
    private Task<Guid> RecordStrengthAsync(Guid exerciseId, params (decimal Kilograms, int Reps, bool IsWarmup)[] sets)
    {
        return RecordStrengthAsync(exerciseId, MeasurementForm.WeightAndReps, sets);
    }

    private async Task<Guid> RecordStrengthAsync(Guid exerciseId, MeasurementForm form, params (decimal Kilograms, int Reps, bool IsWarmup)[] sets)
    {
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(false)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, exerciseId, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        Guid setId = Guid.Empty;
        foreach ((decimal kilograms, int count, bool isWarmup) in sets)
        {
            _workspace.Clock.Advance(TimeSpan.FromMinutes(2));
            Assert.True(Weight.TryFromKilograms(kilograms, out Weight? weight));
            Assert.True(Repetitions.TryFromCount(count, out Repetitions? reps));
            Assert.True(SetMeasurement.TryCreate(form, weight, reps, duration: null, out SetMeasurement? measurement));
            setId = Guid.NewGuid();
            Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, activityId, setId, measurement, isWarmup, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        }

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        await _workspace.WhenSettledAsync().ConfigureAwait(false);
        return setId;
    }

    private async Task RecordRunAsync(int? metres, int? averageBpm)
    {
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(false)).Session!.Id;
        _workspace.Clock.Advance(TimeSpan.FromMinutes(30));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        await _workspace.WhenSettledAsync().ConfigureAwait(false);
        await AddRunAsync(sessionId, metres, averageBpm).ConfigureAwait(false);
    }

    /// <summary>Adds a run with typed values to a completed workout. The run has no start and no stop.</summary>
    /// <param name="sessionId">The completed workout.</param>
    /// <param name="metres">The typed distance, or null.</param>
    /// <param name="averageBpm">The typed average heart rate, or null.</param>
    private async Task AddRunAsync(Guid sessionId, int? metres, int? averageBpm)
    {
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid run = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.Corrections.AddCardioActivityAsync(sessionId, run, CardioType.Running, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        Distance? distance = null;
        if (metres is { } value)
        {
            Assert.True(Distance.TryFromMetres(value, out distance));
        }

        HeartRateBpm? average = null;
        if (averageBpm is { } bpm)
        {
            Assert.True(HeartRateBpm.TryFromBeatsPerMinute(bpm, out average));
        }

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.Corrections.RecordCardioAsync(sessionId, run, distance, resistance: null, average, peakHeartRate: null, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
    }

    /// <summary>Records a finished workout with a run that the user started and stopped.</summary>
    /// <param name="time">The time from the start to the stop of the run.</param>
    private async Task TimedRunAsync(TimeSpan time)
    {
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(false)).Session!.Id;
        Guid run = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddCardioActivityAsync(sessionId, run, CardioType.Running, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.StartCardioAsync(sessionId, run, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        _workspace.Clock.Advance(time);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.StopCardioAsync(sessionId, run, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        await _workspace.WhenSettledAsync().ConfigureAwait(false);
    }

    private async Task<ProgressViewModel> ShowProgressAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(false);
        return Assert.IsType<ProgressViewModel>(_navigator.Current);
    }
}

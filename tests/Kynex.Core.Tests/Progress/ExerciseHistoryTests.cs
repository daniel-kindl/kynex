using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Progress;

/// <summary>
/// R11: the values of the exercise page. Each expected value is a literal that the test states, not a value that the code
/// under test computes.
/// </summary>
public sealed class ExerciseHistoryTests
{
    private static readonly DateTimeOffset s_t0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);
    private static readonly Guid s_first = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 1);
    private static readonly Guid s_second = new(0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 2);

    [Fact]
    public void TheEstimateIsTheBestEpleyValueOfEachWorkout()
    {
        IReadOnlyList<ExercisePoint> points = ExerciseHistory.Points(
            [Lift(s_first, 0, 100m, 6), Lift(s_first, 0, 105m, 3), Lift(s_second, 2, 90m, 10)],
            ExerciseMetric.EstimatedOneRepMax);

        // 100 × (1 + 6 / 30) = 120, 105 × (1 + 3 / 30) = 115.5, 90 × (1 + 10 / 30) = 120.
        Assert.Equal([120m, 120m], points.Select(static point => decimal.Round(point.Value, 6, MidpointRounding.AwayFromZero)));
        Assert.Equal([s_first, s_second], points.Select(static point => point.SessionId));
        Assert.Equal([s_t0, s_t0.AddDays(2)], points.Select(static point => point.StartedAt));
    }

    [Fact]
    public void ASingleRepIsItsOwnMaximumAndNotAnEstimateAboveIt()
    {
        Assert.Equal(140m, Assert.Single(ExerciseHistory.Points([Lift(s_first, 0, 140m, 1)], ExerciseMetric.EstimatedOneRepMax)).Value);
    }

    [Fact]
    public void ASetOfMoreThanTwelveRepsGivesNoEstimateButCountsInTheOtherMetrics()
    {
        ExerciseSet[] sets = [Lift(s_first, 0, 60m, 13), Lift(s_second, 2, 60m, 12)];

        ExercisePoint estimate = Assert.Single(ExerciseHistory.Points(sets, ExerciseMetric.EstimatedOneRepMax));

        Assert.Equal(s_second, estimate.SessionId);
        Assert.Equal(84m, decimal.Round(estimate.Value, 6, MidpointRounding.AwayFromZero));
        Assert.Equal([60m, 60m], ExerciseHistory.Points(sets, ExerciseMetric.TopWeight).Select(static point => point.Value));
        Assert.Equal([780m, 720m], ExerciseHistory.Points(sets, ExerciseMetric.Volume).Select(static point => point.Value));
    }

    [Fact]
    public void TheTopWeightAndTheVolumeComeFromAllSetsOfAWorkout()
    {
        ExerciseSet[] sets = [Lift(s_first, 0, 100m, 5), Lift(s_first, 0, 110m, 2), Lift(s_first, 0, 100m, 4)];

        Assert.Equal(110m, Assert.Single(ExerciseHistory.Points(sets, ExerciseMetric.TopWeight)).Value);
        Assert.Equal(1120m, Assert.Single(ExerciseHistory.Points(sets, ExerciseMetric.Volume)).Value);
    }

    [Fact]
    public void TheOtherFormsUseTheirOwnValues()
    {
        ExerciseSet[] assisted = [Set(MeasurementForm.AssistedReps, 30m, 8, seconds: null), Set(MeasurementForm.AssistedReps, 20m, 5, seconds: null)];
        ExerciseSet[] holds = [Set(MeasurementForm.Duration, kilograms: null, repetitions: null, 45), Set(MeasurementForm.Duration, kilograms: null, repetitions: null, 60)];

        Assert.Equal(20m, Assert.Single(ExerciseHistory.Points(assisted, ExerciseMetric.LeastAssistance)).Value);
        Assert.Equal(8m, Assert.Single(ExerciseHistory.Points(assisted, ExerciseMetric.MostRepetitions)).Value);
        Assert.Equal(13m, Assert.Single(ExerciseHistory.Points(assisted, ExerciseMetric.TotalRepetitions)).Value);
        Assert.Equal(60m, Assert.Single(ExerciseHistory.Points(holds, ExerciseMetric.LongestDuration)).Value);
        Assert.Equal(105m, Assert.Single(ExerciseHistory.Points(holds, ExerciseMetric.TotalDuration)).Value);
    }

    [Theory]
    [InlineData(MeasurementForm.WeightAndReps, new[] { ExerciseMetric.EstimatedOneRepMax, ExerciseMetric.TopWeight, ExerciseMetric.Volume })]
    [InlineData(MeasurementForm.AssistedReps, new[] { ExerciseMetric.LeastAssistance, ExerciseMetric.TotalRepetitions })]
    [InlineData(MeasurementForm.Reps, new[] { ExerciseMetric.MostRepetitions, ExerciseMetric.TotalRepetitions })]
    [InlineData(MeasurementForm.Bodyweight, new[] { ExerciseMetric.MostRepetitions, ExerciseMetric.TotalRepetitions })]
    [InlineData(MeasurementForm.Duration, new[] { ExerciseMetric.LongestDuration, ExerciseMetric.TotalDuration })]
    [InlineData(MeasurementForm.WeightAndDuration, new[] { ExerciseMetric.TopWeight, ExerciseMetric.LongestDuration })]
    public void EachFormHasTheMetricsThatItsSetsCanGive(MeasurementForm form, ExerciseMetric[] metrics)
    {
        Assert.Equal(metrics, ExerciseHistory.MetricsOf(form));
    }

    [Fact]
    public void TheRecordsAreTheHeaviestSetOfEachRepCountAndTheEarliestWinsATie()
    {
        ExerciseSet[] sets = [Lift(s_first, 0, 100m, 5), Lift(s_first, 0, 90m, 8), Lift(s_second, 2, 100m, 5), Lift(s_second, 2, 92.5m, 8), Lift(s_second, 2, 110m, 2)];

        Assert.Equal(
            [(2, 110m, s_second), (5, 100m, s_first), (8, 92.5m, s_second)],
            ExerciseHistory.Records(sets).Select(static set => (set.Measurement.Repetitions!.Count, set.Measurement.Weight!.Kilograms, set.SessionId)));
    }

    [Fact]
    public void AnAssistedRecordIsTheLeastAssistance()
    {
        ExerciseSet record = Assert.Single(ExerciseHistory.Records([Set(MeasurementForm.AssistedReps, 30m, 8, seconds: null), Set(MeasurementForm.AssistedReps, 20m, 8, seconds: null)]));

        Assert.Equal(20m, record.Measurement.Weight!.Kilograms);
    }

    [Fact]
    public void ABodyweightRecordNeedsAnAddedLoadAndTheOtherFormsHaveNone()
    {
        ExerciseSet loaded = Set(MeasurementForm.Bodyweight, 10m, 6, seconds: null);

        Assert.Equal([loaded], ExerciseHistory.Records([Set(MeasurementForm.Bodyweight, kilograms: null, 12, seconds: null), loaded]));
        Assert.Empty(ExerciseHistory.Records([Set(MeasurementForm.Reps, kilograms: null, 12, seconds: null), Set(MeasurementForm.Duration, kilograms: null, repetitions: null, 60)]));
    }

    [Theory]
    [InlineData(ExerciseMetric.TopWeight, 30, 20, 30, 0)]
    [InlineData(ExerciseMetric.TopWeight, 20, 30, 30, 1)]
    [InlineData(ExerciseMetric.LeastAssistance, 20, 30, 20, 0)]
    [InlineData(ExerciseMetric.LeastAssistance, 30, 20, 20, 1)]
    public void TheBestIsTheEarliestOfTheHighestOrTheLeastAssistance(ExerciseMetric metric, int first, int second, int third, int best)
    {
        ExercisePoint[] points =
        [
            new(s_first, s_t0, UtcOffset: null, first),
            new(s_second, s_t0.AddDays(2), UtcOffset: null, second),
            new(s_second, s_t0.AddDays(4), UtcOffset: null, third),
        ];

        Assert.Same(points[best], ExerciseHistory.Best(points, metric));
    }

    [Fact]
    public void NoSetGivesNoPointAndNoRecord()
    {
        Assert.Empty(ExerciseHistory.Points([], ExerciseMetric.Volume));
        Assert.Empty(ExerciseHistory.Records([]));
    }

    private static ExerciseSet Lift(Guid session, int day, decimal kilograms, int repetitions)
    {
        return Set(MeasurementForm.WeightAndReps, kilograms, repetitions, seconds: null) with { SessionId = session, StartedAt = s_t0.AddDays(day) };
    }

    private static ExerciseSet Set(MeasurementForm form, decimal? kilograms, int? repetitions, int? seconds)
    {
        Weight? weight = null;
        Repetitions? count = null;
        Duration? duration = null;
        Assert.True(kilograms is null || Weight.TryFromKilograms(kilograms.Value, out weight));
        Assert.True(repetitions is null || Repetitions.TryFromCount(repetitions.Value, out count));
        Assert.True(seconds is null || Duration.TryFromSeconds(seconds.Value, out duration));
        Assert.True(SetMeasurement.TryCreate(form, weight, count, duration, out SetMeasurement? measurement));
        return new ExerciseSet(s_first, s_t0, UtcOffset: null, measurement);
    }
}

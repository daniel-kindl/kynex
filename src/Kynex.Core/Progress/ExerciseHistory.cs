using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.Training;

namespace Kynex.Core.Progress;

/// <summary>
/// The values of the exercise page (R11), from the working sets of an exercise in the completed workouts. Nothing here is
/// stored, so a correction or a deletion changes the next result.
/// </summary>
public static class ExerciseHistory
{
    private const int MAXIMUM_ESTIMATE_REPETITIONS = 12;
    private const decimal EPLEY_DIVISOR = 30m;

    /// <summary>Gets the most reps of a set that gives an estimated one-rep maximum. With more reps the estimate is not reliable.</summary>
    public static int MaximumEstimateRepetitions => MAXIMUM_ESTIMATE_REPETITIONS;

    /// <summary>Gets the metrics that the sets of a measurement form can give, the first one to show first.</summary>
    /// <param name="form">The measurement form.</param>
    /// <returns>The metrics.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The form is not a defined value.</exception>
    public static IReadOnlyList<ExerciseMetric> MetricsOf(MeasurementForm form)
    {
        return form switch
        {
            MeasurementForm.WeightAndReps => [ExerciseMetric.EstimatedOneRepMax, ExerciseMetric.TopWeight, ExerciseMetric.Volume],
            MeasurementForm.AssistedReps => [ExerciseMetric.LeastAssistance, ExerciseMetric.TotalRepetitions],
            MeasurementForm.Reps or MeasurementForm.Bodyweight => [ExerciseMetric.MostRepetitions, ExerciseMetric.TotalRepetitions],
            MeasurementForm.Duration => [ExerciseMetric.LongestDuration, ExerciseMetric.TotalDuration],
            MeasurementForm.WeightAndDuration => [ExerciseMetric.TopWeight, ExerciseMetric.LongestDuration],
            _ => throw new ArgumentOutOfRangeException(nameof(form), form, message: null),
        };
    }

    /// <summary>Gets the value of a metric for each workout that has one.</summary>
    /// <param name="sets">The working sets, the oldest workout first.</param>
    /// <param name="metric">The metric.</param>
    /// <returns>The points, in the order of the workouts.</returns>
    public static IReadOnlyList<ExercisePoint> Points(IEnumerable<ExerciseSet> sets, ExerciseMetric metric)
    {
        ArgumentNullException.ThrowIfNull(sets);
        List<ExercisePoint> points = [];
        foreach (IGrouping<Guid, ExerciseSet> workout in sets.GroupBy(static set => set.SessionId))
        {
            if (Value([.. workout.Select(static set => set.Measurement)], metric) is { } value)
            {
                ExerciseSet first = workout.First();
                points.Add(new ExercisePoint(first.SessionId, first.StartedAt, first.UtcOffset, value));
            }
        }

        return points;
    }

    /// <summary>
    /// Gets the point with the best value: the lowest for <see cref="ExerciseMetric.LeastAssistance"/>, else the highest.
    /// The earliest point wins a tie.
    /// </summary>
    /// <param name="points">The points, the oldest workout first.</param>
    /// <param name="metric">The metric of the points.</param>
    /// <returns>The best point, or null when there is no point.</returns>
    public static ExercisePoint? Best(IReadOnlyList<ExercisePoint> points, ExerciseMetric metric)
    {
        return metric == ExerciseMetric.LeastAssistance
            ? points.MinBy(static point => point.Value)
            : points.MaxBy(static point => point.Value);
    }

    /// <summary>
    /// Gets the best set of each rep count, the lowest count first: the heaviest weight, or the least assistance. A
    /// bodyweight set counts only with an added load. The forms with no weight or no reps have none. The earliest set wins
    /// a tie.
    /// </summary>
    /// <param name="sets">The working sets, the oldest workout first.</param>
    /// <returns>The records.</returns>
    public static IReadOnlyList<ExerciseSet> Records(IEnumerable<ExerciseSet> sets)
    {
        ArgumentNullException.ThrowIfNull(sets);
        return [.. sets
            .Where(static set => HasRecord(set.Measurement))
            .GroupBy(static set => set.Measurement.Repetitions!.Count)
            .OrderBy(static group => group.Key)
            .Select(static group => group.MaxBy(static set => set.Measurement.Form == MeasurementForm.AssistedReps ? -Kilograms(set.Measurement) : Kilograms(set.Measurement))!)];
    }

    private static bool HasRecord(SetMeasurement measurement)
    {
        return measurement.Form is MeasurementForm.WeightAndReps or MeasurementForm.AssistedReps
            || (measurement.Form == MeasurementForm.Bodyweight && Kilograms(measurement) > 0m);
    }

    private static decimal? Value(IReadOnlyList<SetMeasurement> sets, ExerciseMetric metric)
    {
        return metric switch
        {
            ExerciseMetric.EstimatedOneRepMax => sets.Max(OneRepMax),
            ExerciseMetric.TopWeight => sets.Max(Kilograms),
            ExerciseMetric.Volume => sets.Sum(static set => Kilograms(set) * Repetitions(set)),
            ExerciseMetric.LeastAssistance => sets.Min(Kilograms),
            ExerciseMetric.MostRepetitions => sets.Max(Repetitions),
            ExerciseMetric.TotalRepetitions => sets.Sum(Repetitions),
            ExerciseMetric.LongestDuration => sets.Max(Seconds),
            ExerciseMetric.TotalDuration => sets.Sum(Seconds),
            _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, message: null),
        };
    }

    /// <summary>
    /// Estimates the one-rep maximum of a set with the Epley formula: weight × (1 + reps / 30). A single rep is its own
    /// maximum.
    /// </summary>
    /// <param name="set">The set.</param>
    /// <returns>The estimate in kilograms, or null for a set of more reps than <see cref="MaximumEstimateRepetitions"/>.</returns>
    private static decimal? OneRepMax(SetMeasurement set)
    {
        int repetitions = Repetitions(set);
        return repetitions switch
        {
            1 => Kilograms(set),
            > 1 and <= MAXIMUM_ESTIMATE_REPETITIONS => Kilograms(set) * (1m + (repetitions / EPLEY_DIVISOR)),
            _ => null,
        };
    }

    private static decimal Kilograms(SetMeasurement set)
    {
        return set.Weight?.Kilograms ?? 0m;
    }

    private static int Repetitions(SetMeasurement set)
    {
        return set.Repetitions?.Count ?? 0;
    }

    private static int Seconds(SetMeasurement set)
    {
        return set.Duration?.Seconds ?? 0;
    }
}

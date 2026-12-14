using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.App.Text;
using Kynex.Core.Progress;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The cardio trend of Progress: one value for each workout with a cardio type, the oldest first. Time and distance add
/// the blocks of the type. The average heart rate is the measured average of the workout by HR-001 (AC-026), the same
/// value as the detail. A typed heart rate is not a measurement, so it is not in the chart. A workout with no value
/// keeps its place as a missing value.
/// </summary>
internal static class CardioProgress
{
    /// <summary>Gets the cardio types of the workouts, the type of the newest workout first.</summary>
    /// <param name="workouts">The workouts, the oldest first.</param>
    /// <returns>The types.</returns>
    public static IReadOnlyList<CardioType> Types(IReadOnlyList<WorkoutProgress> workouts)
    {
        return [.. workouts
            .Reverse()
            .SelectMany(static workout => workout.Session.Activities)
            .Where(static activity => activity.Cardio is not null)
            .Select(static activity => activity.Cardio!.Type)
            .Distinct()];
    }

    /// <summary>Shows a series of a cardio type in a chart.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="chart">The chart.</param>
    /// <param name="workouts">The workouts, the oldest first.</param>
    /// <param name="type">The cardio type.</param>
    /// <param name="series">The value.</param>
    /// <param name="unit">The display unit of distance.</param>
    /// <returns>The values that the chart shows.</returns>
    public static IReadOnlyList<ChartPoint> Show(ScreenContext context, ProgressChart chart, IReadOnlyList<WorkoutProgress> workouts, CardioType type, CardioSeries series, DistanceUnit unit)
    {
        List<ChartPoint> points = [];
        foreach (WorkoutProgress workout in workouts)
        {
            List<SessionActivity> blocks = [.. workout.Session.Activities.Where(activity => activity.Cardio?.Type == type)];
            if (blocks.Count > 0)
            {
                points.Add(new ChartPoint(SessionText.ShortDate(context, workout.Session), Value(workout, blocks, series)));
            }
        }

        if (series == CardioSeries.Time)
        {
            chart.ShowTime(points);
        }
        else
        {
            chart.Show(Title(context, series, unit), points, value => Format(context, series, value, unit));
        }

        return points;
    }

    /// <summary>Shows a value of a series with no unit.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="series">The series.</param>
    /// <param name="value">The value: seconds, metres or bpm.</param>
    /// <param name="unit">The display unit of distance.</param>
    /// <returns>The text.</returns>
    public static string Format(ScreenContext context, CardioSeries series, decimal value, DistanceUnit unit)
    {
        return series switch
        {
            CardioSeries.Time => context.Formatter.Duration(TimeSpan.FromSeconds((double)value)),
            CardioSeries.Distance => Distance.TryFromMetres((int)value, out Distance? distance) ? context.Formatter.DistanceNumber(distance, unit) : context.Formatter.Number(value),
            CardioSeries.AverageHeartRate => context.Formatter.Count((int)value),
            _ => context.Formatter.Number(value),
        };
    }

    private static decimal? Value(WorkoutProgress workout, List<SessionActivity> blocks, CardioSeries series)
    {
        return series switch
        {
            CardioSeries.Time => Sum(blocks.Select(block => workout.Session.GetCardioElapsed(block.Id, DateTimeOffset.MaxValue) is { } time ? (decimal?)(decimal)time.TotalSeconds : null)),
            CardioSeries.Distance => Sum(blocks.Select(static block => (decimal?)block.Cardio!.Distance?.Metres)),
            CardioSeries.AverageHeartRate => workout.HeartRate.RoundedAverageBpm,
            _ => null,
        };
    }

    private static decimal? Sum(IEnumerable<decimal?> values)
    {
        List<decimal> known = [.. values.Where(static value => value is not null).Select(static value => value!.Value)];
        return known.Count == 0 ? null : known.Sum();
    }

    private static string Title(ScreenContext context, CardioSeries series, DistanceUnit unit)
    {
        string key = (series, unit) switch
        {
            (CardioSeries.Distance, DistanceUnit.Miles) => TextKey.CHART_DISTANCE_MILES,
            (CardioSeries.Distance, _) => TextKey.CHART_DISTANCE_KILOMETRES,
            _ => TextKey.CHART_HEART_RATE,
        };
        return context.Formatter.Format(key);
    }
}

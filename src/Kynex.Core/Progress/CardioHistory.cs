using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;

namespace Kynex.Core.Progress;

/// <summary>
/// The values of the cardio page (R11), from the completed workouts with a cardio activity of one type. Nothing here is
/// stored, so a correction or a deletion changes the next result.
/// </summary>
public static class CardioHistory
{
    private const decimal METRES_PER_KILOMETRE = 1000m;

    /// <summary>Gets the metrics of a cardio type, the first one to show first.</summary>
    /// <param name="type">The cardio type.</param>
    /// <returns>The metrics.</returns>
    public static IReadOnlyList<CardioMetric> MetricsOf(CardioType type)
    {
        return type is CardioType.Running or CardioType.Walking
            ? [CardioMetric.Pace, CardioMetric.Distance, CardioMetric.HeartRate]
            : [CardioMetric.Time, CardioMetric.Distance, CardioMetric.HeartRate];
    }

    /// <summary>Gets the values of a completed workout for one cardio type.</summary>
    /// <param name="session">The completed workout.</param>
    /// <param name="ledger">The heart rate ledger of the workout, in the order of receipt.</param>
    /// <param name="type">The cardio type.</param>
    /// <returns>The values.</returns>
    public static CardioWorkout Of(WorkoutSession session, IReadOnlyList<HeartRateEntry> ledger, CardioType type)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(ledger);
        SessionActivity[] activities = [.. session.Activities.Where(activity => activity.Cardio?.Type == type)];
        int metres = 0;
        TimeSpan time = TimeSpan.Zero;
        int pacedMetres = 0;
        TimeSpan pacedTime = TimeSpan.Zero;
        foreach (SessionActivity activity in activities)
        {
            int distance = activity.Cardio!.Distance?.Metres ?? 0;
            TimeSpan active = session.GetCardioActiveDuration(activity.Id, DateTimeOffset.MaxValue) ?? TimeSpan.Zero;
            metres += distance;
            time += active;
            if (distance > 0 && active > TimeSpan.Zero)
            {
                pacedMetres += distance;
                pacedTime += active;
            }
        }

        return new CardioWorkout(
            session.Id,
            session.ActivePeriods[0].Start,
            session.UtcOffset,
            metres > 0 ? metres : null,
            time > TimeSpan.Zero ? time : null,
            pacedMetres > 0 ? Seconds(pacedTime) * METRES_PER_KILOMETRE / pacedMetres : null,
            AverageHeartRate(session, ledger, [.. activities.Select(static activity => activity.CardioPeriod).OfType<ActivePeriod>()]));
    }

    /// <summary>Gets the value of a metric for each workout that has one.</summary>
    /// <param name="workouts">The workouts, the oldest first.</param>
    /// <param name="metric">The metric.</param>
    /// <returns>The points, in the order of the workouts.</returns>
    public static IReadOnlyList<ExercisePoint> Points(IEnumerable<CardioWorkout> workouts, CardioMetric metric)
    {
        ArgumentNullException.ThrowIfNull(workouts);
        List<ExercisePoint> points = [];
        foreach (CardioWorkout workout in workouts)
        {
            if (Value(workout, metric) is { } value)
            {
                points.Add(new ExercisePoint(workout.SessionId, workout.StartedAt, workout.UtcOffset, value));
            }
        }

        return points;
    }

    /// <summary>
    /// Gets the point with the best value: the lowest pace, the longest distance or the longest time. The earliest point
    /// wins a tie.
    /// </summary>
    /// <param name="points">The points, the oldest workout first.</param>
    /// <param name="metric">The metric of the points.</param>
    /// <returns>The best point, or null when there is no point and for a heart rate, which has no best.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The metric is not a defined value.</exception>
    public static ExercisePoint? Best(IReadOnlyList<ExercisePoint> points, CardioMetric metric)
    {
        return metric switch
        {
            CardioMetric.Pace => points.MinBy(static point => point.Value),
            CardioMetric.Distance or CardioMetric.Time => points.MaxBy(static point => point.Value),
            CardioMetric.HeartRate => null,
            _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, message: null),
        };
    }

    private static decimal? Value(CardioWorkout workout, CardioMetric metric)
    {
        return metric switch
        {
            CardioMetric.Pace => workout.SecondsPerKilometre,
            CardioMetric.Distance => workout.Metres,
            CardioMetric.Time => workout.Time is { } time ? Seconds(time) : null,
            CardioMetric.HeartRate => workout.AverageHeartRate,
            _ => throw new ArgumentOutOfRangeException(nameof(metric), metric, message: null),
        };
    }

    /// <summary>Averages the covered intervals of the workout (HR-001) over the part that is inside a cardio activity.</summary>
    /// <param name="session">The workout.</param>
    /// <param name="ledger">The heart rate ledger.</param>
    /// <param name="periods">The periods of the cardio activities.</param>
    /// <returns>The time-weighted average in bpm, or null with no covered time in an activity.</returns>
    private static decimal? AverageHeartRate(WorkoutSession session, IReadOnlyList<HeartRateEntry> ledger, ActivePeriod[] periods)
    {
        long covered = 0;
        decimal weighted = 0;
        foreach (HeartRatePoint point in HeartRateMetrics.Intervals(session, ledger, DateTimeOffset.MaxValue))
        {
            long ticks = periods.Sum(period => Overlap(point, period));
            covered += ticks;
            weighted += (decimal)point.BeatsPerMinute * ticks;
        }

        return covered == 0 ? null : weighted / covered;
    }

    private static long Overlap(HeartRatePoint point, ActivePeriod period)
    {
        DateTimeOffset start = point.Start > period.Start ? point.Start : period.Start;
        DateTimeOffset end = period.End is { } stop && stop < point.End ? stop : point.End;
        return Math.Max(0, (end - start).Ticks);
    }

    private static decimal Seconds(TimeSpan time)
    {
        return time.Ticks / (decimal)TimeSpan.TicksPerSecond;
    }
}

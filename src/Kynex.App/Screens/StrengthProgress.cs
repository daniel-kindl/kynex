using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.App.Text;
using Kynex.Core.Progress;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The strength texts of Progress (STR-001): the trend of an exercise, its personal records and the volume by muscle
/// group, in the display unit. Warm-up sets add no volume and no record.
/// </summary>
internal static class StrengthProgress
{
    /// <summary>Shows a lifted volume in the display unit.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="kilograms">The volume in kg x reps.</param>
    /// <param name="unit">The display unit.</param>
    /// <returns>For example "2,100 kg × reps".</returns>
    public static string Volume(ScreenContext context, decimal kilograms, WeightUnit unit)
    {
        return context.Formatter.Format(unit == WeightUnit.Pounds ? TextKey.VOLUME_POUNDS : TextKey.VOLUME_KILOGRAMS, VolumeNumber(context, kilograms, unit));
    }

    /// <summary>Shows the trend of an exercise in a chart.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="chart">The chart.</param>
    /// <param name="sessions">The completed workouts of the period.</param>
    /// <param name="exercise">The exercise.</param>
    /// <param name="unit">The display unit.</param>
    public static void ShowTrend(ScreenContext context, ProgressChart chart, IReadOnlyList<WorkoutSession> sessions, ExerciseSnapshot exercise, WeightUnit unit)
    {
        Dictionary<Guid, WorkoutSession> byId = sessions.ToDictionary(static session => session.Id);
        StrengthMeasure measure = StrengthMetrics.MeasureOf(exercise.Form);
        List<ChartPoint> points = [.. StrengthMetrics.Trend(sessions, ExerciseKey.Of(exercise))
            .Select(point => new ChartPoint(SessionText.ShortDate(context, byId[point.SessionId]), point.Value))];
        if (measure == StrengthMeasure.Duration)
        {
            chart.ShowTime(points);
            return;
        }

        chart.Show(Title(context, measure, unit), points, value => Value(context, measure, value, unit));
    }

    /// <summary>Gets the muscle groups with a share of the volume, the largest share first.</summary>
    /// <param name="volume">The volume of the period.</param>
    /// <returns>The muscle groups.</returns>
    public static IReadOnlyList<MuscleGroup> MuscleGroups(StrengthVolume volume)
    {
        return [.. volume.ByMuscle.Where(static pair => pair.Value > 0m).OrderByDescending(static pair => pair.Value).ThenBy(static pair => pair.Key).Select(static pair => pair.Key)];
    }

    /// <summary>
    /// Shows the volume trend of a muscle group (R-025): one bar for each workout of the period with lifted volume. A
    /// workout that trained other muscle groups only shows 0 for this group.
    /// </summary>
    /// <param name="context">The screen context.</param>
    /// <param name="chart">The chart.</param>
    /// <param name="sessions">The completed workouts of the period, the oldest first.</param>
    /// <param name="group">The muscle group.</param>
    /// <param name="unit">The display unit.</param>
    public static void ShowMuscleTrend(ScreenContext context, ProgressChart chart, IReadOnlyList<WorkoutSession> sessions, MuscleGroup group, WeightUnit unit)
    {
        List<ChartPoint> points = [];
        foreach (WorkoutSession session in sessions)
        {
            StrengthVolume volume = StrengthMetrics.Volume([session]);
            if (volume.Total > 0m)
            {
                points.Add(new ChartPoint(SessionText.ShortDate(context, session), volume.ByMuscle.GetValueOrDefault(group)));
            }
        }

        string title = context.Formatter.Format(unit == WeightUnit.Pounds ? TextKey.CHART_MUSCLE_POUNDS : TextKey.CHART_MUSCLE_KILOGRAMS, context.Formatter.Format(TextKey.Muscle(group)));
        chart.Show(title, points, value => VolumeNumber(context, value, unit));
    }

    /// <summary>Gets the personal records of an exercise as lines.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="records">The records from all completed workouts, not only the workouts of the period: a record has no period.</param>
    /// <param name="unit">The display unit.</param>
    /// <returns>One line for each record: the kind and the date of the record, and its set.</returns>
    public static IEnumerable<DetailLine> Records(ScreenContext context, IReadOnlyList<StrengthRecord> records, WeightUnit unit)
    {
        return records.Select(record => new DetailLine(
            context.Formatter.Format(
                TextKey.RECORD_LABEL,
                RecordLabel(context, record),
                context.Formatter.ShortDate(DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(record.CompletedAt, context.TimeZone).DateTime), SessionText.Today(context))),
            context.Formatter.SetValues(record.Measurement, unit)));
    }

    /// <summary>Gets the volume of each muscle group as lines, the largest share first.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="volume">The volume of the period.</param>
    /// <param name="unit">The display unit.</param>
    /// <returns>One line for each muscle group with a share, then the volume with no muscle group.</returns>
    public static IEnumerable<DetailLine> Muscles(ScreenContext context, StrengthVolume volume, WeightUnit unit)
    {
        if (volume.Total <= 0m)
        {
            yield break;
        }

        foreach (KeyValuePair<MuscleGroup, decimal> share in volume.ByMuscle.OrderByDescending(static pair => pair.Value).ThenBy(static pair => pair.Key))
        {
            yield return new DetailLine(context.Formatter.Format(TextKey.Muscle(share.Key)), Share(context, share.Value, volume.Total, unit));
        }

        if (volume.Unassigned > 0m)
        {
            yield return new DetailLine(context.Formatter.Format(TextKey.MUSCLE_UNASSIGNED), Share(context, volume.Unassigned, volume.Total, unit));
        }
    }

    private static string Share(ScreenContext context, decimal kilograms, decimal total, WeightUnit unit)
    {
        int percent = (int)Math.Round(kilograms * 100m / total, MidpointRounding.AwayFromZero);
        return context.Formatter.Format(TextKey.MUSCLE_SHARE, Volume(context, kilograms, unit), context.Formatter.Count(percent));
    }

    private static string VolumeNumber(ScreenContext context, decimal kilograms, WeightUnit unit)
    {
        decimal shown = unit == WeightUnit.Pounds ? Weight.ToPounds(kilograms) : kilograms;
        return context.Formatter.Count((int)Math.Round(shown, MidpointRounding.AwayFromZero));
    }

    private static string Title(ScreenContext context, StrengthMeasure measure, WeightUnit unit)
    {
        string key = (measure, unit) switch
        {
            (StrengthMeasure.Volume, WeightUnit.Pounds) => TextKey.CHART_VOLUME_POUNDS,
            (StrengthMeasure.Volume, _) => TextKey.CHART_VOLUME_KILOGRAMS,
            (StrengthMeasure.LeastAssistance, WeightUnit.Pounds) => TextKey.CHART_ASSISTANCE_POUNDS,
            (StrengthMeasure.LeastAssistance, _) => TextKey.CHART_ASSISTANCE_KILOGRAMS,
            _ => TextKey.CHART_REPETITIONS,
        };
        return context.Formatter.Format(key);
    }

    /// <summary>Shows a value of a trend that is not a time. A time trend uses <see cref="ProgressChart.ShowTime"/>.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="measure">The measure of the trend: a volume, an assistance or a number of reps.</param>
    /// <param name="value">The value.</param>
    /// <param name="unit">The display unit.</param>
    /// <returns>The value with no unit.</returns>
    private static string Value(ScreenContext context, StrengthMeasure measure, decimal value, WeightUnit unit)
    {
        return measure == StrengthMeasure.Volume ? VolumeNumber(context, value, unit) : AssistanceOrRepetitions(context, measure, value, unit);
    }

    private static string AssistanceOrRepetitions(ScreenContext context, StrengthMeasure measure, decimal value, WeightUnit unit)
    {
        return measure == StrengthMeasure.LeastAssistance
            ? context.Formatter.Number(unit == WeightUnit.Pounds ? Weight.ToPounds(value) : value)
            : context.Formatter.Count((int)value);
    }

    private static string RecordLabel(ScreenContext context, StrengthRecord record)
    {
        string repetitions = context.Formatter.Count(record.Repetitions ?? 0);
        bool one = record.Repetitions == 1;
        return record.Kind switch
        {
            RecordKind.HeaviestLoadForRepetitions => context.Formatter.Format(one ? TextKey.RECORD_HEAVIEST_FOR_REPETITIONS_ONE : TextKey.RECORD_HEAVIEST_FOR_REPETITIONS, repetitions),
            RecordKind.LeastAssistance => context.Formatter.Format(one ? TextKey.RECORD_LEAST_ASSISTANCE_ONE : TextKey.RECORD_LEAST_ASSISTANCE, repetitions),
            RecordKind.MostRepetitions => context.Formatter.Format(TextKey.RECORD_MOST_REPETITIONS),
            RecordKind.LongestDuration => context.Formatter.Format(TextKey.RECORD_LONGEST_DURATION),
            RecordKind.HeaviestLoad => context.Formatter.Format(TextKey.RECORD_HEAVIEST_LOAD),
            _ => context.Formatter.Format(TextKey.RECORD_HEAVIEST_LOAD),
        };
    }
}

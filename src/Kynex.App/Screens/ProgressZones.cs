using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.App.Text;
using Kynex.Core.Progress;

namespace Kynex.App.Screens;

/// <summary>The zone totals of Progress (HR-001): the time in each zone of the workouts with zone times, and outside.</summary>
internal static class ProgressZones
{
    /// <summary>Counts the workouts with zone times.</summary>
    /// <param name="workouts">The workouts of the period.</param>
    /// <returns>The number of workouts whose zone times are calculated.</returns>
    public static int Count(IReadOnlyList<WorkoutProgress> workouts)
    {
        return workouts.Count(static workout => workout.HeartRate.Zones.State == ZoneState.Calculated);
    }

    /// <summary>Gets the time in each zone and the time outside the zones, as lines.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="workouts">The workouts of the period.</param>
    /// <returns>One line for each zone, then the time outside, or no line when no workout has zone times.</returns>
    public static IEnumerable<DetailLine> Lines(ScreenContext context, IReadOnlyList<WorkoutProgress> workouts)
    {
        List<ZoneTimes> calculated = [.. workouts.Select(static workout => workout.HeartRate.Zones).Where(static zones => zones.State == ZoneState.Calculated)];
        if (calculated.Count == 0)
        {
            yield break;
        }

        for (int index = 0; index < ZoneSettings.ZoneCount; index++)
        {
            TimeSpan total = calculated.Aggregate(TimeSpan.Zero, (sum, zones) => sum + zones.Durations[index]);
            yield return new DetailLine(context.Formatter.Format(TextKey.ZONE_NAME, context.Formatter.Count(index + 1)), context.Formatter.Duration(total));
        }

        TimeSpan outside = calculated.Aggregate(TimeSpan.Zero, static (sum, zones) => sum + zones.OutOfRange);
        yield return new DetailLine(context.Formatter.Format(TextKey.DETAIL_OUT_OF_RANGE), context.Formatter.Duration(outside));
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.Training;

namespace Kynex.Core.Progress;

/// <summary>
/// Counts the working sets of each muscle group in a week (R11). A week starts on Monday, and a workout is in the week of
/// its local start date, as in History. A set counts once for each primary muscle of its exercise. A custom exercise has no
/// muscle group, so its sets do not count.
/// </summary>
public static class MuscleWeek
{
    private const int DAYS = 7;

    /// <summary>Gets the muscle groups of the exercise catalog, in the order of the catalog.</summary>
    public static IReadOnlyList<string> Muscles { get; } =
        [.. BuiltInExercises.All.SelectMany(static exercise => BuiltInExercises.PrimaryMuscles(exercise.BuiltInKey!)).Distinct(StringComparer.Ordinal)];

    /// <summary>Gets the Monday of the week of a date.</summary>
    /// <param name="date">The date.</param>
    /// <returns>The Monday on the date or before it.</returns>
    public static DateOnly MondayOf(DateOnly date)
    {
        return date.AddDays(-(((int)date.DayOfWeek + DAYS - (int)DayOfWeek.Monday) % DAYS));
    }

    /// <summary>Gets the Monday of the week of a workout.</summary>
    /// <param name="activity">The sets of an exercise in the workout.</param>
    /// <param name="device">The zone of the device now, for a workout without a stored offset.</param>
    /// <returns>The Monday.</returns>
    public static DateOnly MondayOf(ActivitySetCount activity, TimeZoneInfo device)
    {
        ArgumentNullException.ThrowIfNull(activity);
        return MondayOf(DateOnly.FromDateTime(WorkoutCalendar.LocalStart(activity.StartedAt, activity.UtcOffset, device).DateTime));
    }

    /// <summary>Counts the sets of each muscle group in a week. A group without a set has the count 0.</summary>
    /// <param name="activities">The working sets of the completed workouts.</param>
    /// <param name="monday">The first day of the week.</param>
    /// <param name="device">The zone of the device now, for a workout without a stored offset.</param>
    /// <returns>Each muscle group, the most sets first. A tie keeps the order of <see cref="Muscles"/>.</returns>
    public static IReadOnlyList<MuscleSetCount> Count(IEnumerable<ActivitySetCount> activities, DateOnly monday, TimeZoneInfo device)
    {
        ArgumentNullException.ThrowIfNull(activities);
        Dictionary<string, int> counts = Muscles.ToDictionary(static muscle => muscle, static _ => 0, StringComparer.Ordinal);
        foreach (ActivitySetCount activity in activities.Where(activity => MondayOf(activity, device) == monday))
        {
            foreach (string muscle in BuiltInExercises.PrimaryMuscles(activity.BuiltInKey ?? string.Empty))
            {
                counts[muscle] += activity.Sets;
            }
        }

        return [.. Muscles.Select(muscle => new MuscleSetCount(muscle, counts[muscle])).OrderByDescending(static count => count.Sets)];
    }
}

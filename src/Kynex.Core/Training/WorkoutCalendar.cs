using System;
using System.Collections.Generic;
using System.Linq;

namespace Kynex.Core.Training;

/// <summary>
/// Places workouts on local dates (R-024, invariant 11). A workout shows in the UTC offset of its start, so a later
/// time zone change does not move it to another date. A workout is on the date of its start, also when it ends after
/// midnight. A workout that the store kept without an offset shows in the fallback zone.
/// </summary>
public static class WorkoutCalendar
{
    /// <summary>Gets the start of a workout in its local time.</summary>
    /// <param name="session">The workout.</param>
    /// <param name="fallback">The zone for a workout with no offset: the zone of the device.</param>
    /// <returns>The local start, or null for a draft.</returns>
    public static DateTimeOffset? LocalStart(WorkoutSession session, TimeZoneInfo fallback)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.StartedAt is { } start ? ToLocal(session, start, fallback) : null;
    }

    /// <summary>Gets the end of a workout in the local time of its start.</summary>
    /// <param name="session">The workout.</param>
    /// <param name="fallback">The zone for a workout with no offset: the zone of the device.</param>
    /// <returns>The local end, or null for a workout that did not end.</returns>
    public static DateTimeOffset? LocalEnd(WorkoutSession session, TimeZoneInfo fallback)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.EndedAt is { } end ? ToLocal(session, end, fallback) : null;
    }

    /// <summary>Gets an instant of a workout in the local time of its start.</summary>
    /// <param name="session">The workout.</param>
    /// <param name="instant">The instant.</param>
    /// <param name="fallback">The zone for a workout with no offset: the zone of the device.</param>
    /// <returns>The instant with the local offset.</returns>
    public static DateTimeOffset ToLocal(WorkoutSession session, DateTimeOffset instant, TimeZoneInfo fallback)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(fallback);
        return session.UtcOffset is { } offset ? instant.ToOffset(offset) : TimeZoneInfo.ConvertTime(instant, fallback);
    }

    /// <summary>
    /// Groups workouts by the local date of their start: the newest date first, and in a date the newest start first.
    /// A draft has no start and is left out.
    /// </summary>
    /// <param name="sessions">The workouts.</param>
    /// <param name="fallback">The zone for a workout with no offset: the zone of the device.</param>
    /// <returns>The dates with their workouts.</returns>
    public static IReadOnlyList<WorkoutDay> Group(IEnumerable<WorkoutSession> sessions, TimeZoneInfo fallback)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        ArgumentNullException.ThrowIfNull(fallback);
        return
        [
            .. sessions
                .Where(static session => session.StartedAt is not null)
                .GroupBy(session => DateOnly.FromDateTime(LocalStart(session, fallback)!.Value.DateTime))
                .OrderByDescending(static day => day.Key)
                .Select(static day => new WorkoutDay(day.Key, [.. day.OrderByDescending(static session => session.StartedAt).ThenBy(static session => session.Id)])),
        ];
    }
}

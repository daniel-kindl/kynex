using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Kynex.Core.Training;

/// <summary>
/// Places workouts on local dates (R-024, invariant 11). A workout shows in the zone of the device when the device is in
/// the zone of the workout: the zone gave the stored UTC offset at the start. Then each instant shows the clock time of
/// its own date, also after a daylight saving change. In another zone, the workout shows in its stored offset, so a
/// later time zone change does not move it to another date. A workout is on the date of its start, also when it ends
/// after midnight. A workout that the store kept without an offset shows in the zone of the device.
/// </summary>
public static class WorkoutCalendar
{
    /// <summary>Gets the start of a workout in its local time.</summary>
    /// <param name="session">The workout.</param>
    /// <param name="fallback">The zone of the device now.</param>
    /// <returns>The local start, or null for a draft.</returns>
    public static DateTimeOffset? LocalStart(WorkoutSession session, TimeZoneInfo fallback)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.StartedAt is { } start ? ToLocal(session, start, fallback) : null;
    }

    /// <summary>Gets the end of a workout in its local time.</summary>
    /// <param name="session">The workout.</param>
    /// <param name="fallback">The zone of the device now.</param>
    /// <returns>The local end, or null for a workout that did not end.</returns>
    public static DateTimeOffset? LocalEnd(WorkoutSession session, TimeZoneInfo fallback)
    {
        ArgumentNullException.ThrowIfNull(session);
        return session.EndedAt is { } end ? ToLocal(session, end, fallback) : null;
    }

    /// <summary>Gets an instant of a workout in its local time, in the zone of <see cref="ZoneOf"/>.</summary>
    /// <param name="session">The workout.</param>
    /// <param name="instant">The instant.</param>
    /// <param name="fallback">The zone of the device now.</param>
    /// <returns>The instant with the local offset.</returns>
    public static DateTimeOffset ToLocal(WorkoutSession session, DateTimeOffset instant, TimeZoneInfo fallback)
    {
        return TimeZoneInfo.ConvertTime(instant, ZoneOf(session, fallback));
    }

    /// <summary>
    /// Gets the zone in which a workout shows and in which the correction reads a typed time. It is the zone of the device
    /// when the workout has no stored offset, or when the zone of the device gave the stored offset at the start. Else it
    /// is a zone with the fixed stored offset, because Kynex does not know the zone of the workout.
    /// </summary>
    /// <param name="session">The workout.</param>
    /// <param name="device">The zone of the device now.</param>
    /// <returns>The zone.</returns>
    public static TimeZoneInfo ZoneOf(WorkoutSession session, TimeZoneInfo device)
    {
        ArgumentNullException.ThrowIfNull(session);
        ArgumentNullException.ThrowIfNull(device);
        return session is { UtcOffset: { } offset, StartedAt: { } start } && device.GetUtcOffset(start) != offset
            ? TimeZoneInfo.CreateCustomTimeZone("UTC" + offset.ToString(offset < TimeSpan.Zero ? @"\-hh\:mm" : @"\+hh\:mm", CultureInfo.InvariantCulture), offset, displayName: null, standardDisplayName: null)
            : device;
    }

    /// <summary>
    /// Reads a local date and time in a zone. A time that the clock skips at a daylight saving change moves later by the
    /// skipped time: 02:30 on a day when the clock goes from 02:00 to 03:00 is 03:30. A time that the clock shows twice
    /// is the first of the two, with the offset before the change.
    /// </summary>
    /// <param name="local">The local date and time.</param>
    /// <param name="zone">The zone.</param>
    /// <returns>The instant with the offset of the zone at that instant.</returns>
    public static DateTimeOffset Resolve(DateTime local, TimeZoneInfo zone)
    {
        ArgumentNullException.ThrowIfNull(zone);
        DateTime clock = DateTime.SpecifyKind(local, DateTimeKind.Unspecified);
        return zone.IsInvalidTime(clock)
            ? TimeZoneInfo.ConvertTime(new DateTimeOffset(clock, zone.GetUtcOffset(clock.AddDays(-1))), zone)
            : new DateTimeOffset(clock, zone.IsAmbiguousTime(clock) ? zone.GetAmbiguousTimeOffsets(clock).Max() : zone.GetUtcOffset(clock));
    }

    /// <summary>
    /// Groups workouts by the local date of their start: the newest date first, and in a date the newest start first.
    /// A draft has no start and is left out.
    /// </summary>
    /// <param name="sessions">The workouts.</param>
    /// <param name="fallback">The zone of the device now.</param>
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

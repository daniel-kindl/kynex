using System;

namespace Kynex.Core.Training;

/// <summary>
/// The rest after a recorded set. The remaining time is the duration minus the active session time since the start, so a
/// session pause freezes it. Kynex stores only these values and calculates the remaining time when it is read.
/// </summary>
/// <param name="ActivityId">The activity of the set that started the rest.</param>
/// <param name="StartedAt">The start instant.</param>
/// <param name="Duration">The duration in whole seconds, with the adjustments of this rest.</param>
public sealed record RestTimer(Guid ActivityId, DateTimeOffset StartedAt, TimeSpan Duration)
{
    /// <summary>Gets the longest rest: one day.</summary>
    public static TimeSpan Maximum { get; } = TimeSpan.FromDays(1);

    /// <summary>Checks a rest duration or a rest default: whole seconds from zero to one day.</summary>
    /// <param name="duration">The duration.</param>
    /// <returns>True when the duration is valid.</returns>
    public static bool IsValidDuration(TimeSpan duration)
    {
        return duration >= TimeSpan.Zero && duration <= Maximum && duration.Ticks % TimeSpan.TicksPerSecond == 0;
    }

    /// <summary>Throws when an optional rest duration is given and is not valid.</summary>
    /// <param name="duration">The duration, or null.</param>
    /// <param name="parameterName">The name of the parameter.</param>
    /// <exception cref="ArgumentOutOfRangeException">The duration is not whole seconds from zero to one day.</exception>
    internal static void RequireValidOrNone(TimeSpan? duration, string parameterName)
    {
        if (duration is { } value)
        {
            RequireValid(value, parameterName);
        }
    }

    /// <summary>Throws when a rest adjustment is not whole seconds.</summary>
    /// <param name="change">The adjustment.</param>
    /// <param name="parameterName">The name of the parameter.</param>
    /// <exception cref="ArgumentException">The adjustment is not whole seconds.</exception>
    internal static void RequireWholeSeconds(TimeSpan change, string parameterName)
    {
        if (change.Ticks % TimeSpan.TicksPerSecond != 0)
        {
            throw new ArgumentException("A rest adjustment is whole seconds.", parameterName);
        }
    }

    /// <summary>Throws when a rest duration is not valid.</summary>
    /// <param name="duration">The duration.</param>
    /// <param name="parameterName">The name of the parameter.</param>
    /// <exception cref="ArgumentOutOfRangeException">The duration is not whole seconds from zero to one day.</exception>
    internal static void RequireValid(TimeSpan duration, string parameterName)
    {
        if (!IsValidDuration(duration))
        {
            throw new ArgumentOutOfRangeException(parameterName, duration, "A rest is whole seconds from zero to one day.");
        }
    }
}

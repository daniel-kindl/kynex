using System;
using System.Diagnostics.CodeAnalysis;

namespace Kynex.Core.Training;

/// <summary>The duration of a set, in whole seconds, the canonical unit.</summary>
public sealed record Duration
{
    private const int MINIMUM_SECONDS = 1;

    private const int MAXIMUM_SECONDS = 86_400;

    private Duration(int seconds)
    {
        Seconds = seconds;
    }

    /// <summary>Gets the duration in whole seconds.</summary>
    public int Seconds { get; }

    /// <summary>Creates a duration. A valid duration is from 1 s to 24 h (86400 s).</summary>
    /// <param name="seconds">The duration in whole seconds.</param>
    /// <param name="duration">The duration, or null when the value is not valid.</param>
    /// <returns>True when the value is valid.</returns>
    public static bool TryFromSeconds(int seconds, [NotNullWhen(true)] out Duration? duration)
    {
        duration = seconds is >= MINIMUM_SECONDS and <= MAXIMUM_SECONDS ? new Duration(seconds) : null;
        return duration is not null;
    }

    /// <summary>Gets the duration as a time span.</summary>
    /// <returns>The time span.</returns>
    public TimeSpan ToTimeSpan()
    {
        return TimeSpan.FromSeconds(Seconds);
    }
}

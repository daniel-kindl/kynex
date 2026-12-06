using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.Linq;

namespace Kynex.Core.Progress;

/// <summary>
/// The heart rate zone settings of the user (P-002): an optional age, an optional maximum heart rate and the six
/// boundary percentages of the five zones. A workout freezes them as a <see cref="ZoneSnapshot"/> when it starts, so a
/// later change applies only to the next workouts.
/// </summary>
public sealed record ZoneSettings
{
    private const int ZONE_COUNT = 5;
    private const int ESTIMATE_BASE = 220;

    private ZoneSettings(int? age, int? maximumBpm, IReadOnlyList<int> percents)
    {
        Age = age;
        MaximumBpm = maximumBpm;
        Percents = percents;
    }

    /// <summary>Gets the shipped percentages: 50, 60, 70, 80, 90 and 100% of the maximum heart rate.</summary>
    public static IReadOnlyList<int> DefaultPercents { get; } = [50, 60, 70, 80, 90, 100];

    /// <summary>Gets the shipped settings: the default percentages, and no age and no maximum, so the zones are not configured.</summary>
    public static ZoneSettings Default { get; } = new(age: null, maximumBpm: null, DefaultPercents);

    /// <summary>Gets the youngest age that Kynex accepts.</summary>
    public static int MinimumAge => 13;

    /// <summary>Gets the oldest age that Kynex accepts.</summary>
    public static int MaximumAge => 100;

    /// <summary>Gets the lowest maximum heart rate in bpm that Kynex accepts.</summary>
    public static int LowestMaximumBpm => 100;

    /// <summary>Gets the highest maximum heart rate in bpm that Kynex accepts.</summary>
    public static int HighestMaximumBpm => 250;

    /// <summary>Gets the lowest boundary percentage that Kynex accepts.</summary>
    public static int LowestPercent => 30;

    /// <summary>Gets the highest boundary percentage that Kynex accepts.</summary>
    public static int HighestPercent => 100;

    /// <summary>Gets the number of zones.</summary>
    public static int ZoneCount => ZONE_COUNT;

    /// <summary>Gets the age of the user, or null.</summary>
    public int? Age { get; }

    /// <summary>Gets the maximum heart rate that the user entered, or null.</summary>
    public int? MaximumBpm { get; }

    /// <summary>Gets the six boundary percentages, in rising order: the lower bound of each zone and the top of zone 5.</summary>
    public IReadOnlyList<int> Percents { get; }

    /// <summary>Gets where the maximum comes from: the entered maximum first, then the age estimate.</summary>
    public MaximumSource Source => (MaximumBpm, Age) switch
    {
        (not null, _) => MaximumSource.Entered,
        (null, not null) => MaximumSource.AgeEstimate,
        _ => MaximumSource.None,
    };

    /// <summary>Gets the maximum heart rate that the zones use, or null when the zones are not configured.</summary>
    public int? EffectiveMaximumBpm => MaximumBpm ?? (ESTIMATE_BASE - Age);

    /// <summary>Creates settings.</summary>
    /// <param name="age">The age from <see cref="MinimumAge"/> to <see cref="MaximumAge"/>, or null.</param>
    /// <param name="maximumBpm">The maximum from <see cref="LowestMaximumBpm"/> to <see cref="HighestMaximumBpm"/>, or null.</param>
    /// <param name="percents">Six percentages that rise strictly, from <see cref="LowestPercent"/> to <see cref="HighestPercent"/>.</param>
    /// <param name="settings">The settings, or null when a value is not valid.</param>
    /// <returns>True when each value is valid.</returns>
    public static bool TryCreate(int? age, int? maximumBpm, IReadOnlyList<int> percents, [NotNullWhen(true)] out ZoneSettings? settings)
    {
        ArgumentNullException.ThrowIfNull(percents);
        bool valid = age is null || (age >= MinimumAge && age <= MaximumAge);
        valid &= maximumBpm is null || (maximumBpm >= LowestMaximumBpm && maximumBpm <= HighestMaximumBpm);
        valid &= percents.Count == ZONE_COUNT + 1 && percents.All(static percent => percent >= LowestPercent && percent <= HighestPercent) && RisesStrictly(percents);
        settings = valid ? new ZoneSettings(age, maximumBpm, [.. percents]) : null;
        return valid;
    }

    /// <summary>Tells if values rise strictly.</summary>
    /// <param name="values">The values.</param>
    /// <returns>True when each value is more than the value before it.</returns>
    internal static bool RisesStrictly(IReadOnlyList<int> values)
    {
        for (int index = 1; index < values.Count; index++)
        {
            if (values[index] <= values[index - 1])
            {
                return false;
            }
        }

        return true;
    }
}

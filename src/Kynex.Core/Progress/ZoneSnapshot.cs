using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Kynex.Core.Progress;

/// <summary>
/// The zone thresholds that a workout froze when it started (HR-001 step 6), or a derived view that an explicit
/// recalculation added later. It keeps the boundaries in bpm, so a later settings change never changes it. A zone is
/// the range from its lower boundary up to the next lower boundary, and zone 5 includes its top.
/// </summary>
public sealed record ZoneSnapshot
{
    private ZoneSnapshot(MaximumSource source, int? maximumBpm, IReadOnlyList<int> boundaries)
    {
        Source = source;
        MaximumBpm = maximumBpm;
        Boundaries = boundaries;
    }

    /// <summary>Gets the snapshot of settings with no age and no maximum.</summary>
    public static ZoneSnapshot NotConfigured { get; } = new(MaximumSource.None, maximumBpm: null, []);

    /// <summary>Gets where the maximum came from.</summary>
    public MaximumSource Source { get; }

    /// <summary>Gets the maximum heart rate of the zones, or null when they are not configured.</summary>
    public int? MaximumBpm { get; }

    /// <summary>Gets the six boundaries in bpm, in rising order, or an empty list when the zones are not configured.</summary>
    public IReadOnlyList<int> Boundaries { get; }

    /// <summary>Gets a value indicating whether the snapshot has zones.</summary>
    public bool IsConfigured => Source != MaximumSource.None;

    /// <summary>
    /// Freezes settings. Each boundary is the maximum times its percentage, divided by 100 and rounded half away from zero.
    /// </summary>
    /// <param name="settings">The settings.</param>
    /// <returns>The snapshot.</returns>
    public static ZoneSnapshot Freeze(ZoneSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (settings.EffectiveMaximumBpm is not { } maximum)
        {
            return NotConfigured;
        }

        int[] boundaries = new int[settings.Percents.Count];
        for (int index = 0; index < boundaries.Length; index++)
        {
            boundaries[index] = (int)Math.Round(maximum * settings.Percents[index] / 100m, MidpointRounding.AwayFromZero);
        }

        return new ZoneSnapshot(settings.Source, maximum, boundaries);
    }

    /// <summary>Restores a stored snapshot.</summary>
    /// <param name="source">Where the maximum came from.</param>
    /// <param name="maximumBpm">The maximum, or null for <see cref="MaximumSource.None"/>.</param>
    /// <param name="boundaries">Six boundaries that rise strictly, or none for <see cref="MaximumSource.None"/>.</param>
    /// <param name="snapshot">The snapshot, or null when the values do not agree.</param>
    /// <returns>True when the values agree.</returns>
    public static bool TryRestore(MaximumSource source, int? maximumBpm, IReadOnlyList<int> boundaries, [NotNullWhen(true)] out ZoneSnapshot? snapshot)
    {
        ArgumentNullException.ThrowIfNull(boundaries);
        bool valid = source switch
        {
            MaximumSource.None => maximumBpm is null && boundaries.Count == 0,
            MaximumSource.AgeEstimate or MaximumSource.Entered =>
                maximumBpm is > 0 && boundaries.Count == ZoneSettings.ZoneCount + 1 && boundaries[0] > 0 && ZoneSettings.RisesStrictly(boundaries),
            _ => false,
        };
        snapshot = null;
        if (valid)
        {
            snapshot = source == MaximumSource.None ? NotConfigured : new ZoneSnapshot(source, maximumBpm, [.. boundaries]);
        }

        return valid;
    }

    /// <summary>Finds the zone of a heart rate.</summary>
    /// <param name="beatsPerMinute">The heart rate.</param>
    /// <returns>The zone from 1 to 5, or null when the rate is out of range or the zones are not configured.</returns>
    public int? ZoneOf(int beatsPerMinute)
    {
        if (!IsConfigured || beatsPerMinute < Boundaries[0] || beatsPerMinute > Boundaries[^1])
        {
            return null;
        }

        for (int zone = Boundaries.Count - 2; zone >= 0; zone--)
        {
            if (beatsPerMinute >= Boundaries[zone])
            {
                return zone + 1;
            }
        }

        return null;
    }
}

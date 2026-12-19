using System;
using System.Collections.Generic;
using Kynex.Core.Progress;
using Kynex.Core.Training;

namespace Kynex.Core.Backup;

/// <summary>
/// The settings of the user in a backup file. A null value means that the user did not set it, so Kynex uses the shipped
/// default.
/// </summary>
/// <param name="Units">The display units, or null.</param>
/// <param name="GlobalRest">The global rest default, or null.</param>
/// <param name="Zones">The zone settings, or null.</param>
/// <param name="ExerciseRests">The rest override of each exercise.</param>
/// <param name="Favorites">The favorite exercises.</param>
/// <param name="LeadIn">The lead-in before a timed set, or null.</param>
/// <param name="OvertimeExercises">The exercises that count on past the target of a timed set.</param>
/// <param name="TimerAlert">The setting Timer alerts, or null.</param>
public sealed record BackupSettings(
    DisplayUnits? Units,
    TimeSpan? GlobalRest,
    ZoneSettings? Zones,
    IReadOnlyDictionary<Guid, TimeSpan> ExerciseRests,
    IReadOnlySet<Guid> Favorites,
    TimeSpan? LeadIn,
    IReadOnlySet<Guid> OvertimeExercises,
    TimerAlertMode? TimerAlert = null)
{
    /// <summary>Gets the settings of a phone where the user set nothing.</summary>
    public static BackupSettings Empty { get; } = new(Units: null, GlobalRest: null, Zones: null, new Dictionary<Guid, TimeSpan>(), new HashSet<Guid>(), LeadIn: null, new HashSet<Guid>());
}

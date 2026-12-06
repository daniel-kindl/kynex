using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.Backup;

namespace Kynex.Infrastructure.Backup;

/// <summary>
/// What a restore wrote into the staging copy, as identifiers and content checksums. The check after the write reads the
/// staging copy again and compares it with this expectation before the copy goes live.
/// </summary>
internal sealed class RestoreExpectation
{
    /// <summary>Gets the content of each workout that the restore wrote.</summary>
    public Dictionary<Guid, string> Workouts { get; } = [];

    /// <summary>Gets the workouts that must have a tombstone and no row.</summary>
    public HashSet<Guid> Deleted { get; } = [];

    /// <summary>Gets the content of each routine that the restore wrote.</summary>
    public Dictionary<Guid, string> Routines { get; } = [];

    /// <summary>Gets the routines that the restore removed.</summary>
    public HashSet<Guid> RemovedRoutines { get; } = [];

    /// <summary>Gets the content of each custom exercise that the restore wrote.</summary>
    public Dictionary<Guid, string> Exercises { get; } = [];

    /// <summary>Gets the custom exercises that the restore removed.</summary>
    public HashSet<Guid> RemovedExercises { get; } = [];

    /// <summary>Gets or sets a value indicating whether the restore wrote the settings.</summary>
    public bool SettingsWritten { get; set; }

    /// <summary>Gets or sets the checksum of the settings that the restore wrote.</summary>
    public string? Settings { get; set; }

    /// <summary>Gets or sets a value indicating whether the restore wrote the schedule.</summary>
    public bool ScheduleWritten { get; set; }

    /// <summary>Gets or sets the checksum of the schedule that the restore wrote.</summary>
    public string? Schedule { get; set; }

    /// <summary>Tells whether the digest of the staging copy has each write of the restore.</summary>
    /// <param name="staging">The digest of the staging copy.</param>
    /// <returns>True when each write is in the staging copy.</returns>
    public bool IsMetBy(HistoryDigest staging)
    {
        Dictionary<Guid, string> workouts = staging.Workouts.ToDictionary(static workout => workout.Id, static workout => workout.Content);
        HashSet<Guid> tombstones = [.. staging.Tombstones.Select(static tombstone => tombstone.SessionId)];
        return Has(workouts, Workouts)
            && Deleted.All(id => tombstones.Contains(id) && !workouts.ContainsKey(id))
            && Has(staging.Routines.ToDictionary(static routine => routine.Id, static routine => routine.Content), Routines)
            && !staging.Routines.Any(routine => RemovedRoutines.Contains(routine.Id))
            && Has(staging.Exercises.ToDictionary(static exercise => exercise.Id, static exercise => exercise.Content), Exercises)
            && !staging.Exercises.Any(exercise => RemovedExercises.Contains(exercise.Id))
            && (!SettingsWritten || string.Equals(staging.Settings, Settings, StringComparison.Ordinal))
            && (!ScheduleWritten || string.Equals(staging.Schedule, Schedule, StringComparison.Ordinal));
    }

    private static bool Has(Dictionary<Guid, string> actual, Dictionary<Guid, string> expected)
    {
        return expected.All(pair => actual.TryGetValue(pair.Key, out string? content) && string.Equals(content, pair.Value, StringComparison.Ordinal));
    }
}

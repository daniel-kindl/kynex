using System;
using System.Collections.Generic;
using Kynex.Core.Training;

namespace Kynex.Core.Backup;

/// <summary>
/// The records of one side of a restore, the backup file or the phone, as identities and content checksums. The planner
/// compares two digests and needs no record content.
/// </summary>
/// <param name="Workouts">The completed workouts.</param>
/// <param name="Tombstones">The tombstones of the deleted workouts.</param>
/// <param name="Routines">The routines.</param>
/// <param name="Exercises">The custom exercises.</param>
/// <param name="Settings">The SHA-256 of the settings as one record, or null when the user set no setting.</param>
/// <param name="Schedule">The SHA-256 of the weekly schedule as one record, or null when the schedule is empty.</param>
public sealed record HistoryDigest(
    IReadOnlyList<WorkoutDigest> Workouts,
    IReadOnlyList<WorkoutTombstone> Tombstones,
    IReadOnlyList<RecordDigest> Routines,
    IReadOnlyList<RecordDigest> Exercises,
    string? Settings,
    string? Schedule)
{
    /// <summary>
    /// Gets the highest revision that the phone knows for each workout identifier, from a sync record of a workout that is
    /// not on the phone now. The backup file leaves this empty.
    /// </summary>
    public IReadOnlyDictionary<Guid, long> KnownRevisions { get; init; } = new Dictionary<Guid, long>();
}

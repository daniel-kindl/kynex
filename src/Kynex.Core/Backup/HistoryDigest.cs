using System;
using System.Collections.Generic;
using System.Linq;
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
    /// Gets the highest revision that a Health Connect sync record of the phone holds for each workout identifier. The
    /// restore writes a higher revision, so that Health Connect accepts the change. The backup file leaves this empty.
    /// </summary>
    public IReadOnlyDictionary<Guid, long> KnownRevisions { get; init; } = new Dictionary<Guid, long>();

    /// <summary>Tells whether another digest has the same records with the same content and revisions.</summary>
    /// <param name="other">The other digest.</param>
    /// <returns>True when nothing changed between the two digests.</returns>
    public bool Matches(HistoryDigest other)
    {
        ArgumentNullException.ThrowIfNull(other);
        return Workouts.OrderBy(static workout => workout.Id).SequenceEqual(other.Workouts.OrderBy(static workout => workout.Id))
            && Tombstones.OrderBy(static tombstone => tombstone.SessionId).SequenceEqual(other.Tombstones.OrderBy(static tombstone => tombstone.SessionId))
            && Routines.OrderBy(static routine => routine.Id).SequenceEqual(other.Routines.OrderBy(static routine => routine.Id))
            && Exercises.OrderBy(static exercise => exercise.Id).SequenceEqual(other.Exercises.OrderBy(static exercise => exercise.Id))
            && string.Equals(Settings, other.Settings, StringComparison.Ordinal)
            && string.Equals(Schedule, other.Schedule, StringComparison.Ordinal)
            && KnownRevisions.OrderBy(static known => known.Key).SequenceEqual(other.KnownRevisions.OrderBy(static known => known.Key));
    }
}

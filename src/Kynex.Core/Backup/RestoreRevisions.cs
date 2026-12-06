using System;
using System.Collections.Generic;
using System.Linq;

namespace Kynex.Core.Backup;

/// <summary>
/// Gives the revision of each workout or tombstone that a restore writes. A record that the phone knows, as a row or as a
/// sync record, gets a revision above each revision that the phone knows, so Health Connect takes the new version. A
/// record with a new identifier keeps the revision of the file.
/// </summary>
/// <param name="backup">The digest of the file.</param>
/// <param name="local">The digest of the phone.</param>
internal sealed class RestoreRevisions(HistoryDigest backup, HistoryDigest local)
{
    private readonly Dictionary<Guid, long> _backup = backup.Workouts.ToDictionary(static workout => workout.Id, static workout => workout.Revision);
    private readonly Dictionary<Guid, long> _deletions = backup.Tombstones.ToDictionary(static tombstone => tombstone.SessionId, static tombstone => tombstone.Revision);
    private readonly Dictionary<Guid, long> _local = local.Workouts.ToDictionary(static workout => workout.Id, static workout => workout.Revision);
    private readonly IReadOnlyDictionary<Guid, long> _known = local.KnownRevisions;

    /// <summary>Gives the revision of a write.</summary>
    /// <param name="id">The workout.</param>
    /// <param name="step">The write.</param>
    /// <param name="action">The action of the preview.</param>
    /// <returns>The revision.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The step is not defined.</exception>
    public long Of(Guid id, RestoreStepKind step, RestoreAction action)
    {
        long known = _known.GetValueOrDefault(id);
        long row = _local.GetValueOrDefault(id);
        return step switch
        {
            RestoreStepKind.Insert => known == 0 ? _backup[id] : Math.Max(_backup[id], known) + 1,
            RestoreStepKind.Overwrite => Math.Max(_backup[id], Math.Max(row, known)) + 1,
            RestoreStepKind.InsertCopy => _backup[id],
            RestoreStepKind.InsertTombstone => Math.Max(_deletions[id], known + 1),
            RestoreStepKind.Delete when action == RestoreAction.RemoveLocal => Math.Max(row, known) + 1,
            RestoreStepKind.Delete or RestoreStepKind.MoveThenDelete => Math.Max(Math.Max(row, known) + 1, _deletions[id]),
            _ => throw new ArgumentOutOfRangeException(nameof(step), step, "The step is not defined."),
        };
    }
}

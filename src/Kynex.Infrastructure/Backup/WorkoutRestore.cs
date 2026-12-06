using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.Backup;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;

namespace Kynex.Infrastructure.Backup;

/// <summary>
/// Writes the workouts and the tombstones of a restore into the staging copy. A workout of the file keeps its ledger and
/// its zone views. A replaced workout loses its old rows only inside the staging copy, and the triggers still guard the
/// ledger: the restore writes a tombstone, deletes the rows and then removes the tombstone.
/// </summary>
/// <param name="unit">The unit on the staging copy.</param>
/// <param name="rows">The restore SQL on the staging copy.</param>
/// <param name="steps">The writes of the plan by record.</param>
/// <param name="expected">The expectation that the writes add to.</param>
/// <param name="now">The time of the restore.</param>
internal sealed class WorkoutRestore(
    SqliteSessionUnit unit,
    RestoreRows rows,
    IReadOnlyDictionary<RecordKey, RestoreStep> steps,
    RestoreExpectation expected,
    DateTimeOffset now)
{
    /// <summary>Writes the deletions, the moves and the tombstones that need no workout of the file.</summary>
    /// <param name="tombstones">The tombstones of the file.</param>
    public void ApplyLocal(IReadOnlyList<WorkoutTombstone> tombstones)
    {
        Dictionary<Guid, WorkoutTombstone> deletions = tombstones.ToDictionary(static tombstone => tombstone.SessionId);
        foreach (RestoreStep step in steps.Values.Where(static step => step.Key.Kind == RestoreKind.Workout))
        {
            Guid id = step.Key.Id;
            DateTimeOffset deletedAt = deletions.TryGetValue(id, out WorkoutTombstone? tombstone) ? tombstone.DeletedAt : now;
            if (step.Kind == RestoreStepKind.MoveThenDelete)
            {
                WorkoutSession local = unit.Find(id)!;
                Write(WorkoutCopies.Copy(local, Guid.NewGuid(), local.Revision, newChildIds: true), unit.ReadHeartRate(id), unit.ReadZoneViews(id));
            }

            if (step.Kind is RestoreStepKind.Delete or RestoreStepKind.MoveThenDelete)
            {
                unit.Delete(new WorkoutTombstone(id, step.Revision, deletedAt));
                _ = expected.Deleted.Add(id);
            }
            else if (step.Kind == RestoreStepKind.InsertTombstone)
            {
                rows.InsertTombstone(new WorkoutTombstone(id, step.Revision, deletedAt));
                _ = expected.Deleted.Add(id);
            }
        }
    }

    /// <summary>Writes a workout of the file when the plan has a write for it.</summary>
    /// <param name="workout">The workout of the file.</param>
    public void Apply(BackupWorkout workout)
    {
        WorkoutSession session = workout.Session;
        if (!steps.TryGetValue(new RecordKey(RestoreKind.Workout, session.Id), out RestoreStep? step) || step is null)
        {
            return;
        }

        if (step.Kind == RestoreStepKind.Overwrite)
        {
            unit.Delete(new WorkoutTombstone(session.Id, step.Revision, now));
            rows.DeleteTombstone(session.Id);
        }

        Guid id = step.Kind == RestoreStepKind.InsertCopy ? Guid.NewGuid() : session.Id;
        bool newChildIds = step.Kind == RestoreStepKind.InsertCopy || rows.IsChildIdTaken(id, StoredValue.ToJson(WorkoutCopies.ChildIds(session)));
        Write(WorkoutCopies.Copy(session, id, step.Revision, newChildIds), workout.HeartRate, workout.Zones);
    }

    private void Write(WorkoutSession session, IReadOnlyList<HeartRateEntry> ledger, IReadOnlyList<SessionZoneView> zones)
    {
        unit.Save(session);
        foreach (HeartRateEntry entry in ledger)
        {
            unit.AppendHeartRate(session.Id, entry);
        }

        foreach (SessionZoneView view in zones)
        {
            unit.AddZoneView(session.Id, view);
        }

        expected.Workouts[session.Id] = BackupDigests.Workout(new BackupWorkout(session, ledger, zones)).Content;
    }
}

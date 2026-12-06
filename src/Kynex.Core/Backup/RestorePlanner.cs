using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.Training;

namespace Kynex.Core.Backup;

/// <summary>
/// Compares the digest of a backup file with the digest of the phone, and gives the preview and then the plan of a
/// restore. Records match on their stable identifiers. The planner reads no record content and changes nothing.
/// </summary>
/// <remarks>
/// A deleted workout never comes back: a local tombstone wins in both modes. A routine has no tombstone, so a routine that
/// the user deleted on the phone is an addition in the preview, with its name.
/// </remarks>
public static class RestorePlanner
{
    private static readonly RecordKey SettingsKey = new(RestoreKind.Settings, Guid.Empty);
    private static readonly RecordKey ScheduleKey = new(RestoreKind.Schedule, Guid.Empty);

    /// <summary>Gives the preview of a restore.</summary>
    /// <param name="backup">The digest of the file.</param>
    /// <param name="local">The digest of the phone.</param>
    /// <param name="mode">The restore mode.</param>
    /// <returns>The preview.</returns>
    public static RestorePreview Preview(HistoryDigest backup, HistoryDigest local, RestoreMode mode)
    {
        ArgumentNullException.ThrowIfNull(backup);
        ArgumentNullException.ThrowIfNull(local);
        List<RestoreItem> items = [];
        items.AddRange(CompareWorkouts(backup, local, mode));
        items.AddRange(CompareTombstones(backup, local, mode));
        items.AddRange(CompareRecords(RestoreKind.Routine, backup.Routines, local.Routines, mode));
        items.AddRange(CompareRecords(RestoreKind.Exercise, backup.Exercises, local.Exercises, mode));
        AddSingle(items, SettingsKey, backup.Settings, local.Settings, mode);
        AddSingle(items, ScheduleKey, backup.Schedule, local.Schedule, mode);
        return new RestorePreview(mode, items, backup, local);
    }

    /// <summary>Gives the plan of a restore with the choice of the user for each conflict.</summary>
    /// <param name="preview">The preview.</param>
    /// <param name="choices">The choice for each conflict.</param>
    /// <returns>The plan.</returns>
    /// <exception cref="ArgumentException">A conflict has no choice, or a choice that its record kind does not allow.</exception>
    public static RestorePlan Resolve(RestorePreview preview, IReadOnlyDictionary<RecordKey, ConflictChoice> choices)
    {
        ArgumentNullException.ThrowIfNull(preview);
        ArgumentNullException.ThrowIfNull(choices);
        RestoreRevisions revisions = new(preview.Backup, preview.Local);
        List<RestoreStep> steps = [];
        foreach (RestoreItem item in preview.Items)
        {
            RestoreStepKind? kind = item.Action == RestoreAction.Conflict ? Choose(item, choices) : StepOf(item.Action);
            if (kind is { } step)
            {
                steps.Add(new RestoreStep(item.Key, step, item.Key.Kind == RestoreKind.Workout ? revisions.Of(item.Key.Id, step, item.Action) : 0));
            }
        }

        return new RestorePlan(preview.Mode, steps, preview.Local);
    }

    private static IEnumerable<RestoreItem> CompareWorkouts(HistoryDigest backup, HistoryDigest local, RestoreMode mode)
    {
        Dictionary<Guid, WorkoutDigest> rows = local.Workouts.ToDictionary(static workout => workout.Id);
        HashSet<Guid> deleted = [.. local.Tombstones.Select(static tombstone => tombstone.SessionId)];
        foreach (WorkoutDigest workout in backup.Workouts)
        {
            RestoreAction action = (deleted.Contains(workout.Id), rows.GetValueOrDefault(workout.Id)) switch
            {
                (true, _) => RestoreAction.DeletedOnPhone,
                (false, null) => RestoreAction.Add,
                (false, { } row) when string.Equals(row.Content, workout.Content, StringComparison.Ordinal) => RestoreAction.Identical,
                _ => mode == RestoreMode.Merge ? RestoreAction.Conflict : RestoreAction.ReplaceLocal,
            };
            yield return new RestoreItem(new RecordKey(RestoreKind.Workout, workout.Id), action, Name: null, workout.StartedAt);
        }

        if (mode == RestoreMode.Merge)
        {
            yield break;
        }

        HashSet<Guid> inBackup = [.. backup.Workouts.Select(static workout => workout.Id), .. backup.Tombstones.Select(static tombstone => tombstone.SessionId)];
        foreach (WorkoutDigest row in local.Workouts.Where(row => !inBackup.Contains(row.Id)))
        {
            yield return new RestoreItem(new RecordKey(RestoreKind.Workout, row.Id), RestoreAction.RemoveLocal, Name: null, row.StartedAt);
        }
    }

    private static IEnumerable<RestoreItem> CompareTombstones(HistoryDigest backup, HistoryDigest local, RestoreMode mode)
    {
        Dictionary<Guid, WorkoutDigest> rows = local.Workouts.ToDictionary(static workout => workout.Id);
        HashSet<Guid> deleted = [.. local.Tombstones.Select(static tombstone => tombstone.SessionId)];
        foreach (WorkoutTombstone tombstone in backup.Tombstones)
        {
            RecordKey key = new(RestoreKind.Workout, tombstone.SessionId);
            WorkoutDigest? row = rows.GetValueOrDefault(tombstone.SessionId);
            RestoreAction action = (deleted.Contains(tombstone.SessionId), row) switch
            {
                (true, _) => RestoreAction.Identical,
                (false, null) => RestoreAction.AddTombstone,
                (false, { } changed) when mode == RestoreMode.Merge && changed.Revision >= tombstone.Revision => RestoreAction.Conflict,
                _ => RestoreAction.DeleteLocal,
            };
            yield return new RestoreItem(key, action, Name: null, row?.StartedAt) { BackupDeletes = action == RestoreAction.Conflict };
        }
    }

    private static IEnumerable<RestoreItem> CompareRecords(RestoreKind kind, IReadOnlyList<RecordDigest> backup, IReadOnlyList<RecordDigest> local, RestoreMode mode)
    {
        Dictionary<Guid, RecordDigest> rows = local.ToDictionary(static record => record.Id);
        foreach (RecordDigest record in backup)
        {
            RestoreAction action = rows.GetValueOrDefault(record.Id) switch
            {
                null => RestoreAction.Add,
                { } row when string.Equals(row.Content, record.Content, StringComparison.Ordinal) => RestoreAction.Identical,
                _ => mode == RestoreMode.Merge ? RestoreAction.Conflict : RestoreAction.ReplaceLocal,
            };
            yield return new RestoreItem(new RecordKey(kind, record.Id), action, record.Name, StartedAt: null);
        }

        if (mode == RestoreMode.Replace)
        {
            HashSet<Guid> inBackup = [.. backup.Select(static record => record.Id)];
            foreach (RecordDigest row in local.Where(row => !inBackup.Contains(row.Id)))
            {
                yield return new RestoreItem(new RecordKey(kind, row.Id), RestoreAction.RemoveLocal, row.Name, StartedAt: null);
            }
        }
    }

    private static void AddSingle(List<RestoreItem> items, RecordKey key, string? backup, string? local, RestoreMode mode)
    {
        RestoreAction? action = (backup, local) switch
        {
            (null, null) => null,
            (null, _) => mode == RestoreMode.Replace ? RestoreAction.RemoveLocal : null,
            (_, null) => RestoreAction.Add,
            _ when string.Equals(backup, local, StringComparison.Ordinal) => RestoreAction.Identical,
            _ => mode == RestoreMode.Merge ? RestoreAction.Conflict : RestoreAction.ReplaceLocal,
        };
        if (action is { } value)
        {
            items.Add(new RestoreItem(key, value, Name: null, StartedAt: null));
        }
    }

    private static RestoreStepKind? StepOf(RestoreAction action)
    {
        return action switch
        {
            RestoreAction.Add => RestoreStepKind.Insert,
            RestoreAction.AddTombstone => RestoreStepKind.InsertTombstone,
            RestoreAction.DeleteLocal or RestoreAction.RemoveLocal => RestoreStepKind.Delete,
            RestoreAction.ReplaceLocal => RestoreStepKind.Overwrite,
            RestoreAction.Identical or RestoreAction.DeletedOnPhone or RestoreAction.Conflict => null,
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, "The action is not defined."),
        };
    }

    private static RestoreStepKind? Choose(RestoreItem item, IReadOnlyDictionary<RecordKey, ConflictChoice> choices)
    {
        bool allowed = choices.TryGetValue(item.Key, out ConflictChoice choice) && RestorePreview.Choices(item.Key.Kind).Contains(choice);
        return (choice, item.BackupDeletes) switch
        {
            _ when !allowed => throw new ArgumentException("Each conflict needs a choice that its record kind allows.", nameof(choices)),
            (ConflictChoice.KeepLocal, _) => null,
            (ConflictChoice.UseBackup, true) => RestoreStepKind.Delete,
            (ConflictChoice.UseBackup, false) => RestoreStepKind.Overwrite,
            (_, true) => RestoreStepKind.MoveThenDelete,
            _ => RestoreStepKind.InsertCopy,
        };
    }
}

using System;
using System.Collections.Generic;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Backup;

/// <summary>The SQL that a backup needs and that the session unit does not have. Each statement is one literal.</summary>
/// <param name="createCommand">Creates a command in the transaction of the backup.</param>
internal sealed class BackupRows(Func<SqliteCommand> createCommand)
{
    /// <summary>Reads each tombstone.</summary>
    /// <returns>The tombstones.</returns>
    public List<WorkoutTombstone> ListTombstones()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT session_id, revision, deleted_utc FROM workout_tombstone ORDER BY session_id;";
        using SqliteDataReader reader = command.ExecuteReader();
        List<WorkoutTombstone> tombstones = [];
        while (reader.Read())
        {
            tombstones.Add(new WorkoutTombstone(Guid.Parse(reader.GetString(0)), reader.GetInt64(1), StoredValue.ToInstant(reader.GetString(2))));
        }

        return tombstones;
    }

    /// <summary>Reads the rest override of each exercise.</summary>
    /// <returns>The rest overrides by exercise.</returns>
    public Dictionary<Guid, TimeSpan> ListExerciseRests()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT exercise_id, rest_seconds FROM exercise_rest ORDER BY exercise_id;";
        using SqliteDataReader reader = command.ExecuteReader();
        Dictionary<Guid, TimeSpan> rests = [];
        while (reader.Read())
        {
            rests.Add(Guid.Parse(reader.GetString(0)), StoredRest.ReadOptional(reader, 1)!.Value);
        }

        return rests;
    }

    /// <summary>Reads the exercises that count on past the target of a timed set.</summary>
    /// <returns>The exercise identifiers.</returns>
    public HashSet<Guid> ListOvertimeExercises()
    {
        using SqliteCommand command = createCommand();
        command.CommandText = "SELECT exercise_id FROM exercise_timer WHERE overtime = 1 ORDER BY exercise_id;";
        using SqliteDataReader reader = command.ExecuteReader();
        HashSet<Guid> exercises = [];
        while (reader.Read())
        {
            _ = exercises.Add(Guid.Parse(reader.GetString(0)));
        }

        return exercises;
    }

    /// <summary>Reads the identifiers of the completed workouts, oldest first.</summary>
    /// <returns>The identifiers.</returns>
    public List<Guid> ListCompletedIds()
    {
        using SqliteCommand command = createCommand();
        command.CommandText =
            "SELECT s.id FROM workout_session AS s WHERE s.state = 'completed' "
            + "ORDER BY (SELECT min(p.started_utc) FROM session_active_period AS p WHERE p.session_id = s.id), s.id;";
        using SqliteDataReader reader = command.ExecuteReader();
        List<Guid> ids = [];
        while (reader.Read())
        {
            ids.Add(Guid.Parse(reader.GetString(0)));
        }

        return ids;
    }
}

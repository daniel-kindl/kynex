using System;
using System.Collections.Generic;
using Kynex.Core.Backup;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Backup;

/// <summary>Reads the complete local history of the store in one transaction, so the backup is one consistent state.</summary>
/// <param name="connection">The open connection.</param>
/// <param name="transaction">The read transaction.</param>
internal sealed class HistoryExport(SqliteConnection connection, SqliteTransaction transaction)
{
    private readonly SqliteSessionUnit _unit = new(connection, transaction);

    private BackupRows Rows => field ??= new(CreateCommand);

    /// <summary>Reads the library. The sensors are empty: the writer adds the sensors that the ledgers name.</summary>
    /// <returns>The library.</returns>
    public BackupLibrary ReadLibrary()
    {
        BackupSettings settings = new(
            _unit.FindDisplayUnits(),
            _unit.FindGlobalRest(),
            _unit.FindZoneSettings(),
            Rows.ListExerciseRests(),
            _unit.ReadFavoriteExerciseIds(),
            _unit.FindLeadIn(),
            Rows.ListOvertimeExercises(),
            _unit.FindTimerAlert());
        return new BackupLibrary(
            _unit.ReadCustomExercises(),
            _unit.ListRoutines(),
            settings,
            [],
            Rows.ListTombstones());
    }

    /// <summary>Reads each completed workout with its ledger and zone views, one at a time, oldest first.</summary>
    /// <returns>The workouts.</returns>
    public IEnumerable<BackupWorkout> ReadWorkouts()
    {
        foreach (Guid id in Rows.ListCompletedIds())
        {
            yield return new BackupWorkout(_unit.Find(id)!, _unit.ReadHeartRate(id), _unit.ReadZoneViews(id));
        }
    }

    private SqliteCommand CreateCommand()
    {
        SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        return command;
    }
}

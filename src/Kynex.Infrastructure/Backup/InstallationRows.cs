using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Backup;

/// <summary>The SQL of the installation check. Each statement is one literal.</summary>
/// <param name="connection">The connection.</param>
/// <param name="transaction">The transaction.</param>
internal sealed class InstallationRows(SqliteConnection connection, SqliteTransaction transaction)
{
    /// <summary>Reads the identifier of the installation that the store belongs to.</summary>
    /// <returns>The identifier, or null when the store has none.</returns>
    public string? Read()
    {
        using SqliteCommand command = Create();
        command.CommandText = "SELECT installation_id FROM store_installation WHERE id = 1;";
        return command.ExecuteScalar() as string;
    }

    /// <summary>Writes the identifier of this installation.</summary>
    /// <param name="installation">The identifier.</param>
    public void Write(string installation)
    {
        using SqliteCommand command = Create();
        command.CommandText = "INSERT INTO store_installation (id, installation_id) VALUES (1, $id) ON CONFLICT (id) DO UPDATE SET installation_id = excluded.installation_id;";
        _ = command.Parameters.AddWithValue("$id", installation);
        _ = command.ExecuteNonQuery();
    }

    /// <summary>
    /// Keeps each ownership mapping, but as not written and not deleted. The sync then writes each workout again and
    /// deletes the records of each deleted workout, by their Kynex record identifiers only.
    /// </summary>
    public void ResetExport()
    {
        using SqliteCommand command = Create();
        command.CommandText = "UPDATE health_export SET exported_revision = 0, deleted = 0;";
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Deletes the retry queue of the other phone. The next sync makes it again.</summary>
    public void ClearQueue()
    {
        using SqliteCommand command = Create();
        command.CommandText = "DELETE FROM health_queue;";
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Deletes the projections of the sessions of other apps on the other phone. The next import reads them on this phone.</summary>
    public void ClearImport()
    {
        using SqliteCommand command = Create();
        command.CommandText = "DELETE FROM health_import;";
        _ = command.ExecuteNonQuery();
    }

    /// <summary>Deletes the change token and the permission state of the other phone.</summary>
    public void ResetSyncState()
    {
        using SqliteCommand command = Create();
        command.CommandText = "UPDATE health_sync_state SET connected_utc = NULL, change_token = NULL, history_limited = 0;";
        _ = command.ExecuteNonQuery();
    }

    private SqliteCommand Create()
    {
        SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        return command;
    }
}

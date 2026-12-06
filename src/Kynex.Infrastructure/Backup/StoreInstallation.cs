using System;
using System.IO;
using System.Text;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Backup;

/// <summary>
/// Finds a store that Android system backup or a device transfer brought from another installation, and resets the
/// Health Connect sync state that belongs to the other phone. The identifier of the installation is in a file in the
/// no-backup folder, which Android never copies.
/// </summary>
public static class StoreInstallation
{
    /// <summary>
    /// Compares the store with the installation, and resets the sync state of a store from another installation. Then the
    /// sync writes each workout to Health Connect on this phone again with the same record identifiers, so Health Connect
    /// gets no duplicate, and deletes only the records of Kynex. A store without an identifier, for example after an
    /// update from an older version on the same phone, takes the identifier of this installation and keeps its state.
    /// </summary>
    /// <param name="store">The workout store. Its schema is current.</param>
    /// <param name="markerPath">The path of the identifier file in the no-backup folder.</param>
    /// <returns>True when the store came from another installation and the check reset its sync state.</returns>
    /// <exception cref="IOException">The identifier file cannot be read or written.</exception>
    /// <exception cref="SqliteException">The store cannot be read or written.</exception>
    public static bool Check(SqliteWorkoutStore store, string markerPath)
    {
        ArgumentNullException.ThrowIfNull(store);
        ArgumentException.ThrowIfNullOrWhiteSpace(markerPath);
        string installation = ReadOrCreateMarker(markerPath);
        using SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = store.DatabasePath, Pooling = false }.ToString());
        connection.Open();
        using SqliteTransaction transaction = connection.BeginTransaction(deferred: false);
        InstallationRows rows = new(connection, transaction);
        string? stored = rows.Read();
        bool changed = stored is not null && !string.Equals(stored, installation, StringComparison.Ordinal);
        if (changed)
        {
            rows.ResetExport();
            rows.ClearQueue();
            rows.ClearImport();
            rows.ResetSyncState();
        }

        if (!string.Equals(stored, installation, StringComparison.Ordinal))
        {
            rows.Write(installation);
        }

        transaction.Commit();
        return changed;
    }

    private static string ReadOrCreateMarker(string path)
    {
        if (File.Exists(path) && Guid.TryParseExact(File.ReadAllText(path, Encoding.UTF8).Trim(), "D", out Guid existing))
        {
            return existing.ToString("D");
        }

        string created = Guid.NewGuid().ToString("D");
        _ = Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(path))!);
        string temporary = path + ".tmp";
        using (FileStream file = new(temporary, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            file.Write(Encoding.UTF8.GetBytes(created));
            file.Flush(flushToDisk: true);
        }

        File.Move(temporary, path, overwrite: true);
        return created;
    }
}

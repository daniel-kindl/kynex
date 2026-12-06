using System.Linq;
using Kynex.Core.Backup;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Backup;

/// <summary>Reads the digest of a store: the same checksums as the digest of a backup file, and the revisions of the sync.</summary>
internal static class LocalDigest
{
    /// <summary>Reads the digest in a transaction.</summary>
    /// <param name="connection">The open connection.</param>
    /// <param name="transaction">The transaction.</param>
    /// <returns>The digest.</returns>
    public static HistoryDigest Read(SqliteConnection connection, SqliteTransaction transaction)
    {
        HistoryExport export = new(connection, transaction);
        BackupLibrary library = export.ReadLibrary();
        RestoreRows rows = new(() =>
        {
            SqliteCommand command = connection.CreateCommand();
            command.Transaction = transaction;
            return command;
        });
        return new HistoryDigest(
            [.. export.ReadWorkouts().Select(BackupDigests.Workout)],
            library.Tombstones,
            [.. library.Routines.Select(BackupDigests.Routine)],
            [.. library.CustomExercises.Select(BackupDigests.Exercise)],
            BackupDigests.Settings(library.Settings),
            BackupDigests.Schedule(library.Schedule))
        {
            KnownRevisions = rows.ListKnownRevisions(),
        };
    }
}

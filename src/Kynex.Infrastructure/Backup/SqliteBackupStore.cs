using System;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Infrastructure.Storage;

namespace Kynex.Infrastructure.Backup;

/// <summary>Writes the local history of the workout store to a backup file, and restores a backup file into the store.</summary>
public sealed class SqliteBackupStore
{
    private const string EXPORT = "export backup";

    private readonly SqliteWorkoutStore _store;

    /// <summary>Initializes a new instance of the <see cref="SqliteBackupStore"/> class.</summary>
    /// <param name="store">The workout store.</param>
    public SqliteBackupStore(SqliteWorkoutStore store)
    {
        ArgumentNullException.ThrowIfNull(store);
        _store = store;
    }

    /// <summary>Writes the complete local history to a backup file that is not encrypted, in one read transaction.</summary>
    /// <param name="output">The output.</param>
    /// <param name="createdAt">When the backup starts.</param>
    /// <param name="cancellationToken">Cancels the start of the export.</param>
    /// <returns>The summary of the file.</returns>
    internal Task<BackupSummary> ExportAsync(Stream output, DateTimeOffset createdAt, CancellationToken cancellationToken)
    {
        return _store.RunAsync(EXPORT, deferred: true, (connection, transaction) =>
        {
            HistoryExport export = new(connection, transaction);
            return BackupWriter.Write(output, export.ReadLibrary(), export.ReadWorkouts(), createdAt);
        }, cancellationToken);
    }

    /// <summary>Reads a backup file that is not encrypted, and checks all of it.</summary>
    /// <param name="file">The file. The stream must be able to seek.</param>
    /// <param name="limits">The limits.</param>
    /// <returns>The summary and the digest of the file.</returns>
    /// <exception cref="BackupException">The file is not a valid backup file.</exception>
    internal static (BackupSummary Summary, HistoryDigest Digest) Inspect(Stream file, BackupLimits limits)
    {
        using BackupReader reader = BackupReader.Open(file, limits);
        return (reader.Summary, reader.Validate());
    }
}

using System;
using System.IO;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Infrastructure.Storage;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

/// <summary>The database export: a plain SQLite copy of the whole history, through a temporary file that never stays.</summary>
public sealed class DatabaseExportTests : IDisposable
{
    private readonly TemporaryDatabase _database = new();

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task TheExportIsASqliteFileWithTheSchemaVersionAndTheRowsOfTheStore()
    {
        SqliteWorkoutStore store = BackupFiles.Open(_database);
        await BackupHistory.FillAsync(store);
        string target = Path.Combine(Path.GetDirectoryName(_database.Path)!, "export.sqlite");

        FileStream output = new(target, FileMode.CreateNew, FileAccess.Write);
        await using (output.ConfigureAwait(true))
        {
            await BackupFiles.Backup(store).ExportDatabaseAsync(output, TestContext.Current.CancellationToken);
        }

        Assert.Equal("SQLite format 3\0"u8.ToArray(), (await File.ReadAllBytesAsync(target, TestContext.Current.CancellationToken))[..16]);
        Assert.Equal(_database.Scalar("PRAGMA user_version"), Scalar(target, "PRAGMA user_version"));
        Assert.Equal(_database.Scalar("SELECT COUNT(*) FROM workout_session"), Scalar(target, WorkoutCount()));
        Assert.True(Scalar(target, WorkoutCount()) > 0);
        Assert.Empty(WorkFiles(store));
    }

    [Fact]
    public async Task AFailedWriteLeavesNoTemporaryFile()
    {
        SqliteWorkoutStore store = BackupFiles.Open(_database);
        await BackupHistory.FillAsync(store);

        BackupException failure = await Assert.ThrowsAsync<BackupException>(() => BackupFiles.Backup(store).ExportDatabaseAsync(new BrokenStream(), TestContext.Current.CancellationToken));

        Assert.Equal(BackupFailure.StoreFailed, failure.Failure);
        Assert.Empty(WorkFiles(store));
    }

    private static string[] WorkFiles(SqliteWorkoutStore store)
    {
        string folder = BackupFiles.WorkFolder(store);
        return Directory.Exists(folder) ? Directory.GetFiles(folder) : [];
    }

    private static string WorkoutCount()
    {
        return "SELECT COUNT(*) FROM workout_session";
    }

    private static long Scalar(string path, string sql)
    {
        using SqliteConnection connection = new(new SqliteConnectionStringBuilder { DataSource = path, Mode = SqliteOpenMode.ReadOnly, Pooling = false }.ToString());
        connection.Open();
        using SqliteCommand command = connection.CreateCommand();
#pragma warning disable CA2100 // The test passes its own constant SQL.
        command.CommandText = sql;
#pragma warning restore CA2100
        return Convert.ToInt64(command.ExecuteScalar(), System.Globalization.CultureInfo.InvariantCulture);
    }

    /// <summary>An output that fails at its first write, as a full disk does.</summary>
    private sealed class BrokenStream : Stream
    {
        public override bool CanRead => false;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position
        {
            get => throw new NotSupportedException();
            set => throw new NotSupportedException();
        }

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            throw new NotSupportedException();
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new IOException("The disk is full.");
        }
    }
}

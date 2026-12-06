using System;
using System.IO;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Infrastructure.Backup;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

/// <summary>Makes and checks backup files for the tests.</summary>
internal static class BackupFiles
{
    public static readonly DateTimeOffset Now = new(2026, 3, 20, 18, 0, 0, TimeSpan.Zero);

    public static SqliteWorkoutStore Open(TemporaryDatabase database)
    {
        return SqliteWorkoutStore.Open(database.Path, new CollectingLogger<SqliteWorkoutStore>());
    }

    public static SqliteBackupStore Backup(SqliteWorkoutStore store)
    {
        return new SqliteBackupStore(store, WorkFolder(store));
    }

    public static string WorkFolder(SqliteWorkoutStore store)
    {
        return Path.Combine(Path.GetDirectoryName(store.DatabasePath)!, "backup-work");
    }

    public static async Task<byte[]> ExportAsync(SqliteWorkoutStore store)
    {
        MemoryStream output = new();
        await using (output.ConfigureAwait(false))
        {
            _ = await Backup(store).ExportAsync(output, Now, password: null, TestContext.Current.CancellationToken).ConfigureAwait(false);
            return output.ToArray();
        }
    }

    public static async Task<byte[]> ExportFixtureAsync()
    {
        using TemporaryDatabase database = new();
        SqliteWorkoutStore store = Open(database);
        await BackupHistory.FillAsync(store).ConfigureAwait(false);
        return await ExportAsync(store).ConfigureAwait(false);
    }

    public static HistoryDigest Digest(byte[] file)
    {
        return SqliteBackupStore.Inspect(new MemoryStream(file), BackupLimits.Default).Digest;
    }

    public static void AssertFailure(BackupFailure failure, byte[] file, BackupLimits? limits = null)
    {
        BackupException exception = Assert.Throws<BackupException>(() => SqliteBackupStore.Inspect(new MemoryStream(file), limits ?? BackupLimits.Default));
        Assert.Equal(failure, exception.Failure);
    }
}

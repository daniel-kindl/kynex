using System;
using System.IO;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Infrastructure.Backup;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.App.Tests.Support;

/// <summary>The backup of a <see cref="TestWorkspace"/>: the real store or a fake store, a fake picker and a listener.</summary>
/// <param name="folder">The work folder.</param>
internal sealed class TestBackup(string folder)
{
    public FakeBackupFiles Files { get; } = new();

    public RecordingBackupListener Listener { get; } = new();

    public string Folder { get; } = folder;

    /// <summary>Gets or sets a store in place of the real store. The workspace uses it after its next restart.</summary>
    public IBackupStore? Store { get; set; }

    /// <summary>Saves the history of a workspace to a backup file in memory.</summary>
    /// <param name="source">The workspace.</param>
    /// <param name="password">The password, or null.</param>
    /// <returns>The bytes of the file.</returns>
    public static async Task<byte[]> ExportAsync(TestWorkspace source, string? password)
    {
        MemoryStream output = new();
        await using (output.ConfigureAwait(false))
        {
            BackupResult<BackupSummary> result = await source.Services.Backup!.Commands.ExportAsync(output, password, TestWorkspace.Cancel).ConfigureAwait(false);
            Assert.True(result.Succeeded);
            return output.ToArray();
        }
    }

    public BackupServices Create(SqliteWorkoutStore store, TimeProvider clock)
    {
        return new BackupServices(new BackupCommands(Store ?? new SqliteBackupStore(store, Folder), Listener, clock), Files);
    }
}

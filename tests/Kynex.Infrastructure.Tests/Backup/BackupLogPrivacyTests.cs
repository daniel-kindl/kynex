using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Infrastructure.Backup;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

/// <summary>A marker password, a marker folder name and a marker note never appear in a backup log event.</summary>
public sealed class BackupLogPrivacyTests : IDisposable
{
    private const string MARKER_PASSWORD = "marker-password-4e2b";
    private const string MARKER_NOTE = "marker-note-9c1d";
    private const string MARKER_FOLDER = "marker-folder-5a7e";
    private static readonly Guid s_markerWorkout = BackupHistory.Fixed(0x3c3c3c3c, 1);

    private readonly CollectingLogger<BackupLog> _logger = new();
    private readonly TemporaryDatabase _database = new();

    public void Dispose()
    {
        _database.Dispose();
    }

    [Fact]
    public async Task TheFlowLogsNoPasswordPathNoteOrIdentifier()
    {
        SqliteWorkoutStore store = BackupFiles.Open(_database);
        _ = await store.UpdateAsync("fill", static unit =>
        {
            unit.Save(FixtureWorkouts.WithNotes(s_markerWorkout, 1, MARKER_NOTE));
            return true;
        }, TestContext.Current.CancellationToken);
        string folder = Path.Combine(Path.GetDirectoryName(_database.Path)!, MARKER_FOLDER);
        BackupCommands commands = new(new SqliteBackupStore(store, folder), new BackupLog(_logger), new ManualTimeProvider(BackupFiles.Now));
        byte[] file = await ExportAsync(commands);

        StagedBackup staged = (await commands.StageAsync(new MemoryStream(file), TestContext.Current.CancellationToken)).Value!;
        _ = await commands.OpenAsync(staged, "marker-wrong-password", TestContext.Current.CancellationToken);
        BackupContents contents = (await commands.OpenAsync(staged, MARKER_PASSWORD, TestContext.Current.CancellationToken)).Value!;
        RestorePreview preview = (await commands.PreviewAsync(contents, RestoreMode.Replace, TestContext.Current.CancellationToken)).Value!;
        _ = await commands.RestoreAsync(staged, RestorePlanner.Resolve(preview, new Dictionary<RecordKey, ConflictChoice>()), TestContext.Current.CancellationToken);
        StagedBackup broken = (await commands.StageAsync(new MemoryStream([.. file[..^10]]), TestContext.Current.CancellationToken)).Value!;
        _ = await commands.OpenAsync(broken, MARKER_PASSWORD, TestContext.Current.CancellationToken);

        Assert.Equal([80, 82, 83, 82], [.. _logger.Entries.Select(static entry => entry.EventId.Id)]);
        Assert.All(_logger.Entries, static entry =>
        {
            Assert.DoesNotContain("marker", entry.AllText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(s_markerWorkout.ToString(), entry.AllText, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain(Path.DirectorySeparatorChar.ToString(), entry.AllText, StringComparison.Ordinal);
        });
    }

    private static async Task<byte[]> ExportAsync(BackupCommands commands)
    {
        MemoryStream output = new();
        await using (output.ConfigureAwait(false))
        {
            BackupResult<BackupSummary> result = await commands.ExportAsync(output, MARKER_PASSWORD, TestContext.Current.CancellationToken).ConfigureAwait(false);
            Assert.True(result.Succeeded);
            return output.ToArray();
        }
    }
}

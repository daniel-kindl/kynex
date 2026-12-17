using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Backup;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>Settings, Data, Export database: a question first, then a plain SQLite copy of the history.</summary>
public sealed class DatabaseExportScreenTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task TheQuestionWarnsThatTheFileIsNotEncryptedAndTheFirstTapSavesNothing()
    {
        SettingsViewModel screen = await OpenAsync();

        await screen.ExportDatabaseCommand.ExecuteAsync();

        Assert.NotNull(screen.Confirmation);
        Assert.Equal("[ExportDatabaseTitle]", screen.Confirmation.Title);
        Assert.Equal("[ExportDatabaseMessage]", screen.Confirmation.Message);
        Assert.Equal("[ExportDatabaseConfirm]", screen.Confirmation.ConfirmLabel);
        Assert.True(screen.HasOverlay);
        Assert.Null(_workspace.BackupKit.Files.SuggestedName);
        Assert.False(_workspace.BackupKit.Files.HasSaved);
    }

    [Fact]
    public async Task ConfirmingWritesTheSqliteFileUnderTheDatedName()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        SettingsViewModel screen = await OpenAsync();
        await screen.ExportDatabaseCommand.ExecuteAsync();

        await screen.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.Equal("[ExportDatabaseDone]", screen.Status);
        Assert.True(screen.StatusIsSuccess);
        Assert.Equal("[ExportDatabaseFileName]", _workspace.BackupKit.Files.SuggestedName);
        Assert.Equal("application/vnd.sqlite3", _workspace.BackupKit.Files.MimeType);
        Assert.Equal("SQLite format 3\0"u8.ToArray(), _workspace.BackupKit.Files.Saved[..16]);
        Assert.Null(screen.Confirmation);
        Assert.False(screen.HasOverlay);
    }

    [Fact]
    public async Task CancellingTheQuestionOrThePickerChangesNothing()
    {
        SettingsViewModel screen = await OpenAsync();
        await screen.ExportDatabaseCommand.ExecuteAsync();
        await screen.Confirmation!.CancelCommand.ExecuteAsync();

        Assert.Null(screen.Confirmation);
        Assert.False(_workspace.BackupKit.Files.HasSaved);
        Assert.Null(screen.Status);

        _workspace.BackupKit.Files.Cancels = true;
        await screen.ExportDatabaseCommand.ExecuteAsync();
        await screen.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.False(_workspace.BackupKit.Files.HasSaved);
        Assert.Null(screen.Status);
        Assert.Empty(_workspace.BackupKit.Listener.Events);
    }

    [Theory]
    [InlineData(BackupFailure.StoreFailed, "[ExportDatabaseFailed]")]
    [InlineData(BackupFailure.StorageFull, "[BackupStorageFull]")]
    public async Task AFailedExportShowsWhatToDo(BackupFailure failure, string text)
    {
        _workspace.BackupKit.Store = new FakeBackupStore { ExportFailure = failure };
        _workspace.Restart();
        SettingsViewModel screen = await OpenAsync();
        await screen.ExportDatabaseCommand.ExecuteAsync();

        await screen.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.Equal(text, screen.Status);
        Assert.False(screen.StatusIsSuccess);
    }

    private async Task<SettingsViewModel> OpenAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await TestWorkspace.ShowSettingsTabAsync(_navigator).ConfigureAwait(false);
        return Assert.IsType<SettingsViewModel>(_navigator.Current);
    }
}

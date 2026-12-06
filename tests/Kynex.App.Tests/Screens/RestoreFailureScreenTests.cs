using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Backup;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>AC-034 (UI): each failure category shows its text with what the user can do, and the local data does not change.</summary>
public sealed class RestoreFailureScreenTests : IDisposable
{
    private static readonly Guid s_fromFile = new(0x5e5e5e5e, 0, 0x4000, 0x80, 0, 0, 0, 0, 0, 0, 1);
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();
    private readonly FakeBackupStore _store = new();

    public RestoreFailureScreenTests()
    {
        _store.Contents = _store.Contents with
        {
            Digest = _store.Contents.Digest with { Workouts = [new WorkoutDigest(s_fromFile, 1, "file", FakeBackupStore.CreatedAt)] },
        };
        _workspace.BackupKit.Store = _store;
        _workspace.BackupKit.Files.NextFile = [1, 2, 3];
        _workspace.Restart();
    }

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Theory]
    [InlineData(BackupFailure.NotABackup, "[BackupNotABackup]")]
    [InlineData(BackupFailure.Damaged, "[BackupDamaged]")]
    [InlineData(BackupFailure.TooLarge, "[BackupTooLarge]")]
    [InlineData(BackupFailure.NewerVersion, "[BackupNewerVersion]")]
    [InlineData(BackupFailure.InvalidContent, "[BackupInvalidContent]")]
    public async Task AFileThatFailsTheCheckShowsItsCategory(BackupFailure failure, string text)
    {
        _store.OpenFailure = failure;
        RestorePanel restore = await OpenAsync();

        await restore.ChooseCommand.ExecuteAsync();

        Assert.Equal(text, restore.Error);
        Assert.False(restore.HasPreview);
        Assert.Empty(_store.Staged);
    }

    [Fact]
    public async Task AFileLargerThanTheLimitIsNotCopied()
    {
        _store.StageFailure = BackupFailure.TooLarge;
        RestorePanel restore = await OpenAsync();

        await restore.ChooseCommand.ExecuteAsync();

        Assert.Equal("[BackupTooLarge]", restore.Error);
        Assert.False(restore.CancelCommand.CanExecute(parameter: null));
    }

    [Theory]
    [InlineData(BackupFailure.WorkoutOpen, "[BackupWorkoutOpen]")]
    [InlineData(BackupFailure.StorageFull, "[BackupStorageFull]")]
    [InlineData(BackupFailure.StoreFailed, "[BackupStoreFailed]")]
    public async Task ARestoreFailureKeepsThePreviewForAnotherTry(BackupFailure failure, string text)
    {
        _store.RestoreFailure = failure;
        RestorePanel restore = await OpenAsync();
        await restore.ChooseCommand.ExecuteAsync();

        await restore.RestoreCommand.ExecuteAsync();

        Assert.Equal(text, restore.Error);
        Assert.True(restore.HasPreview);
        Assert.False(restore.HasDone);
        _ = Assert.Single(_store.Staged);
    }

    [Fact]
    public async Task AChangeAfterThePreviewShowsANewPreview()
    {
        _store.RestoreFailure = BackupFailure.Changed;
        RestorePanel restore = await OpenAsync();
        await restore.ChooseCommand.ExecuteAsync();
        _store.Local = _store.Contents.Digest;

        await restore.RestoreCommand.ExecuteAsync();

        Assert.Equal("[BackupChanged]", restore.Error);
        Assert.True(restore.ChangesNothing);
        Assert.Equal(2, _store.Calls.FindAll(static call => string.Equals(call, "read local", StringComparison.Ordinal)).Count);
    }

    private async Task<RestorePanel> OpenAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowBackupAsync().ConfigureAwait(false);
        return Assert.IsType<BackupViewModel>(_navigator.Current).Restore;
    }
}

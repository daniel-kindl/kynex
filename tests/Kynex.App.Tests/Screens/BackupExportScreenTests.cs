using System;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Backup;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-041 (UI): a backup file has a password that the user types twice, or no password after an explicit choice. A
/// cancelled picker saves nothing, and a failed export tells the user to delete the file.
/// </summary>
public sealed class BackupExportScreenTests : IDisposable
{
    private const string PASSWORD = "correct horse 7";
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task AnExportWithAPasswordSavesAnEncryptedFileAndClearsThePassword()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        BackupViewModel screen = await OpenAsync();
        screen.Password = PASSWORD;
        screen.PasswordRepeat = PASSWORD;

        await screen.ExportCommand.ExecuteAsync();

        Assert.Equal("[BackupSaved]", screen.Status);
        Assert.Equal("KYNEXENC"u8.ToArray(), _workspace.BackupKit.Files.Saved[..8]);
        Assert.Equal("[BackupFileName]", _workspace.BackupKit.Files.SuggestedName);
        Assert.Equal(string.Empty, screen.Password);
        Assert.Equal(string.Empty, screen.PasswordRepeat);
        Assert.Equal(["exported encrypted=True workouts=1"], _workspace.BackupKit.Listener.Events);
    }

    [Fact]
    public async Task AnExportWithoutAPasswordNeedsAnExplicitChoice()
    {
        BackupViewModel screen = await OpenAsync();

        await screen.ExportCommand.ExecuteAsync();
        Assert.Equal("[BackupPasswordNeeded]", screen.InputStatus);
        Assert.False(_workspace.BackupKit.Files.HasSaved);

        screen.WithoutPassword = true;
        await screen.ExportCommand.ExecuteAsync();

        Assert.False(screen.UsesPassword);
        Assert.Equal("[BackupSavedPlain]", screen.Status);
        Assert.Equal("PK"u8.ToArray(), _workspace.BackupKit.Files.Saved[..2]);
    }

    [Theory]
    [InlineData("seven77", "seven77", "[BackupPasswordShort]")]
    [InlineData("eight888", "eight889", "[BackupPasswordDifferent]")]
    public async Task APasswordThatIsTooShortOrNotTypedTwiceSavesNothing(string password, string repeat, string error)
    {
        BackupViewModel screen = await OpenAsync();
        screen.Password = password;
        screen.PasswordRepeat = repeat;

        await screen.ExportCommand.ExecuteAsync();

        Assert.Equal(error, screen.InputStatus);
        Assert.False(_workspace.BackupKit.Files.HasSaved);
        Assert.Empty(_workspace.BackupKit.Listener.Events);
    }

    [Fact]
    public async Task ACancelledPickerSavesNothing()
    {
        _workspace.BackupKit.Files.Cancels = true;
        BackupViewModel screen = await OpenAsync();
        screen.Password = PASSWORD;
        screen.PasswordRepeat = PASSWORD;

        await screen.ExportCommand.ExecuteAsync();

        Assert.Null(screen.Status);
        Assert.Empty(_workspace.BackupKit.Listener.Events);
    }

    [Theory]
    [InlineData(BackupFailure.StoreFailed, "[BackupExportFailed]")]
    [InlineData(BackupFailure.StorageFull, "[BackupStorageFull]")]
    public async Task AFailedExportShowsWhatToDo(BackupFailure failure, string text)
    {
        _workspace.BackupKit.Store = new FakeBackupStore { ExportFailure = failure };
        _workspace.Restart();
        BackupViewModel screen = await OpenAsync();
        screen.WithoutPassword = true;

        await screen.ExportCommand.ExecuteAsync();

        Assert.Equal(text, screen.Status);
    }

    private async Task<BackupViewModel> OpenAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowBackupAsync().ConfigureAwait(false);
        return Assert.IsType<BackupViewModel>(_navigator.Current);
    }
}

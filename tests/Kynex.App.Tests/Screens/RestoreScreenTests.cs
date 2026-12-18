using System;
using System.IO;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// R17 (UI): the restore shows a preview, holds back the restore until each difference has a chosen version, asks
/// before a replace, and changes nothing on a cancel.
/// </summary>
public sealed class RestoreScreenTests : IDisposable
{
    private const string PASSWORD = "correct horse 7";
    private readonly TestWorkspace _workspace = new();
    private readonly TestWorkspace _oldPhone = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
        _oldPhone.Dispose();
    }

    [Fact]
    public async Task ARestoreOnANewPhoneAddsTheWorkouts()
    {
        Guid workout = await _oldPhone.FinishedWorkoutAsync(sets: 2);
        _workspace.BackupKit.Files.NextFile = await TestBackup.ExportAsync(_oldPhone, password: null);
        RestorePanel restore = (await OpenAsync()).Restore;

        await restore.ChooseCommand.ExecuteAsync();
        Assert.True(restore.HasPreview);
        Assert.True(restore.IsMerge);
        Assert.Contains(new DetailLine("[RestoreCountAdd]", "1"), restore.Counts);
        Assert.False(restore.HasConflicts);

        // An added workout has a count only, so a restore on a new phone does not list each workout.
        Assert.False(restore.HasNamed);
        await restore.RestoreCommand.ExecuteAsync();

        Assert.Equal("[RestoreDone]", restore.Done);
        Assert.False(restore.HasPreview);
        Assert.NotNull(await _workspace.Services.Sessions.FindAsync(workout, TestWorkspace.Cancel));
        Assert.Empty(Directory.EnumerateFiles(_workspace.BackupKit.Folder));
    }

    [Fact]
    public async Task ARestoreLoadsTheTimerAlertSettingForTheCues()
    {
        _ = await _oldPhone.FinishedWorkoutAsync(sets: 1);
        await _oldPhone.Services.Settings.SetTimerAlertAsync(TimerAlertMode.Off, TestWorkspace.Cancel);
        _workspace.BackupKit.Files.NextFile = await TestBackup.ExportAsync(_oldPhone, password: null);
        RestorePanel restore = (await OpenAsync()).Restore;
        Assert.Equal(TimerAlertMode.SoundAndVibration, _workspace.Services.TimerAlerts.Mode);

        await restore.ChooseCommand.ExecuteAsync();
        await restore.RestoreCommand.ExecuteAsync();

        Assert.Equal(TimerAlertMode.Off, _workspace.Services.TimerAlerts.Mode);
    }

    [Fact]
    public async Task AWrongPasswordKeepsThePasswordStep()
    {
        _ = await _oldPhone.FinishedWorkoutAsync(sets: 1);
        _workspace.BackupKit.Files.NextFile = await TestBackup.ExportAsync(_oldPhone, PASSWORD);
        RestorePanel restore = (await OpenAsync()).Restore;

        await restore.ChooseCommand.ExecuteAsync();
        Assert.True(restore.NeedsPassword);
        restore.Password = "correct horse 8";
        await restore.OpenCommand.ExecuteAsync();
        Assert.Equal("[BackupWrongPassword]", restore.Error);
        Assert.True(restore.NeedsPassword);
        restore.Password = PASSWORD;
        await restore.OpenCommand.ExecuteAsync();

        Assert.False(restore.NeedsPassword);
        Assert.False(restore.HasError);
        Assert.True(restore.HasPreview);
        Assert.Equal(string.Empty, restore.Password);
    }

    [Fact]
    public async Task ADifferenceHoldsBackTheRestoreUntilTheUserChoosesAVersion()
    {
        Guid workout = await _oldPhone.FinishedWorkoutAsync(sets: 1);
        _workspace.BackupKit.Files.NextFile = await TestBackup.ExportAsync(_oldPhone, password: null);
        RestorePanel restore = (await OpenAsync()).Restore;
        await restore.ChooseCommand.ExecuteAsync();
        await restore.RestoreCommand.ExecuteAsync();
        _ = await _workspace.Services.Sessions.Corrections.ReplaceNotesAsync(workout, "Changed here", TestWorkspace.Cancel);

        await restore.ChooseCommand.ExecuteAsync();
        ConflictItem conflict = Assert.Single(restore.Conflicts);
        Assert.Equal("[ConflictWorkout]", conflict.Title);
        Assert.True(conflict.CanKeepBoth);
        Assert.True(restore.ChoicesMissing);
        Assert.False(restore.RestoreCommand.CanExecute(parameter: null));
        conflict.IsUseBackup = true;
        Assert.True(restore.RestoreCommand.CanExecute(parameter: null));
        await restore.RestoreCommand.ExecuteAsync();

        WorkoutSession restored = (await _workspace.Services.Sessions.FindAsync(workout, TestWorkspace.Cancel))!;
        Assert.Null(restored.Notes);
        Assert.Equal("[RestoreDone]", restore.Done);
    }

    [Fact]
    public async Task AMergeNamesARoutineThatTheBackupAdds()
    {
        // Plan D6: routines have no tombstone, so a routine that the phone deleted shows by name as an addition.
        _ = await _oldPhone.Services.Routines.CreateAsync(Guid.NewGuid(), "Legs", TestWorkspace.Cancel);
        _workspace.BackupKit.Files.NextFile = await TestBackup.ExportAsync(_oldPhone, password: null);
        RestorePanel restore = (await OpenAsync()).Restore;

        await restore.ChooseCommand.ExecuteAsync();

        Assert.True(restore.HasNamed);
        Assert.Equal([new NamedChange("[RestoreNamedAdd]", "Routine: Legs")], restore.Named);
    }

    [Fact]
    public async Task AReplaceNamesEachRecordThatItRemovesFromThePhone()
    {
        // Plan D7: the preview names each deletion and replacement.
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        _ = await _workspace.Services.Routines.CreateAsync(Guid.NewGuid(), "Push", TestWorkspace.Cancel);
        _ = await _oldPhone.FinishedWorkoutAsync(sets: 1);
        _workspace.BackupKit.Files.NextFile = await TestBackup.ExportAsync(_oldPhone, password: null);
        RestorePanel restore = (await OpenAsync()).Restore;

        await restore.ChooseCommand.ExecuteAsync();
        await restore.ReplaceCommand.ExecuteAsync();

        Assert.Contains(new NamedChange("[RestoreNamedRemoveLocal]", "Routine: Push"), restore.Named);
        Assert.Contains(new NamedChange("[RestoreNamedRemoveLocal]", "[ConflictWorkout]"), restore.Named);
        Assert.DoesNotContain(new NamedChange("[RestoreNamedAdd]", "[ConflictWorkout]"), restore.Named);
    }

    [Fact]
    public async Task AReplaceNamesARecordThatItReplaces()
    {
        // Plan D7: the preview names each replacement.
        Guid workout = await _oldPhone.FinishedWorkoutAsync(sets: 1);
        _workspace.BackupKit.Files.NextFile = await TestBackup.ExportAsync(_oldPhone, password: null);
        RestorePanel restore = (await OpenAsync()).Restore;
        await restore.ChooseCommand.ExecuteAsync();
        await restore.RestoreCommand.ExecuteAsync();
        _ = await _workspace.Services.Sessions.Corrections.ReplaceNotesAsync(workout, "Changed here", TestWorkspace.Cancel);

        await restore.ChooseCommand.ExecuteAsync();
        await restore.ReplaceCommand.ExecuteAsync();

        Assert.Equal([new NamedChange("[RestoreNamedReplaceLocal]", "[ConflictWorkout]")], restore.Named);
    }

    [Fact]
    public async Task AMergeNamesARecordThatTheBackupDeleted()
    {
        // Plan D7: the preview names each deletion, also one that a newer tombstone in the file makes.
        Guid workout = await _oldPhone.FinishedWorkoutAsync(sets: 1);
        _workspace.BackupKit.Files.NextFile = await TestBackup.ExportAsync(_oldPhone, password: null);
        RestorePanel restore = (await OpenAsync()).Restore;
        await restore.ChooseCommand.ExecuteAsync();
        await restore.RestoreCommand.ExecuteAsync();
        _ = await _oldPhone.Services.Sessions.DeleteAsync(workout, TestWorkspace.Cancel);
        _workspace.BackupKit.Files.NextFile = await TestBackup.ExportAsync(_oldPhone, password: null);

        await restore.ChooseCommand.ExecuteAsync();

        Assert.True(restore.IsMerge);
        Assert.Equal([new NamedChange("[RestoreNamedDeleteLocal]", "[ConflictWorkout]")], restore.Named);
    }

    [Fact]
    public async Task AReplaceAsksFirstAndACancelOfTheQuestionChangesNothing()
    {
        Guid local = await _workspace.FinishedWorkoutAsync(sets: 1);
        Guid fromBackup = await _oldPhone.FinishedWorkoutAsync(sets: 1);
        _workspace.BackupKit.Files.NextFile = await TestBackup.ExportAsync(_oldPhone, password: null);
        BackupViewModel screen = await OpenAsync();
        await screen.Restore.ChooseCommand.ExecuteAsync();
        await screen.Restore.ReplaceCommand.ExecuteAsync();
        Assert.True(screen.Restore.IsReplace);
        Assert.Contains(new DetailLine("[RestoreCountRemoveLocal]", "1"), screen.Restore.Counts);

        await screen.Restore.RestoreCommand.ExecuteAsync();
        Assert.True(screen.HasConfirmation);
        Assert.Equal("[RestoreReplaceTitle]", screen.Confirmation!.Title);
        await screen.Confirmation.CancelCommand.ExecuteAsync();
        Assert.False(screen.HasConfirmation);
        Assert.NotNull(await _workspace.Services.Sessions.FindAsync(local, TestWorkspace.Cancel));

        await screen.Restore.RestoreCommand.ExecuteAsync();
        await screen.Confirmation!.ConfirmCommand.ExecuteAsync();

        Assert.Null(await _workspace.Services.Sessions.FindAsync(local, TestWorkspace.Cancel));
        Assert.NotNull(await _workspace.Services.Sessions.FindAsync(fromBackup, TestWorkspace.Cancel));
        Assert.Equal("[RestoreDone]", screen.Restore.Done);
    }

    [Fact]
    public async Task ACancelDeletesTheCopyOfTheFileAndChangesNothing()
    {
        _ = await _oldPhone.FinishedWorkoutAsync(sets: 1);
        _workspace.BackupKit.Files.NextFile = await TestBackup.ExportAsync(_oldPhone, password: null);
        RestorePanel restore = (await OpenAsync()).Restore;
        await restore.ChooseCommand.ExecuteAsync();

        await restore.CancelCommand.ExecuteAsync();

        Assert.False(restore.HasPreview);
        Assert.Empty(Directory.EnumerateFiles(_workspace.BackupKit.Folder));
        Assert.Empty(await _workspace.Services.Sessions.ListCompletedAsync(TestWorkspace.Cancel));
        Assert.DoesNotContain(_workspace.BackupKit.Listener.Events, static item => item.StartsWith("restored", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AFileThatIsNotABackupShowsWhatHappened()
    {
        _workspace.BackupKit.Files.NextFile = "not a backup"u8.ToArray();
        RestorePanel restore = (await OpenAsync()).Restore;

        await restore.ChooseCommand.ExecuteAsync();

        Assert.Equal("[BackupNotABackup]", restore.Error);
        Assert.False(restore.HasPreview);
        Assert.Empty(Directory.EnumerateFiles(_workspace.BackupKit.Folder));
    }

    private async Task<BackupViewModel> OpenAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowBackupAsync().ConfigureAwait(false);
        return Assert.IsType<BackupViewModel>(_navigator.Current);
    }
}

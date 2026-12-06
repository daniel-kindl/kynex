using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Xunit;

namespace Kynex.Core.Tests.Backup;

public sealed class BackupCommandsTests
{
    private const string PASSWORD = "correct horse 7";
    private static readonly DateTimeOffset s_now = new(2026, 4, 2, 7, 30, 0, TimeSpan.Zero);
    private static readonly Guid s_fromFile = new(0x6f1c2a00, 0, 0x4000, 0x80, 0, 0, 0, 0, 0, 0, 1);
    private static readonly Guid s_onPhone = new(0x6f1c2a00, 0, 0x4000, 0x80, 0, 0, 0, 0, 0, 0, 2);
    private readonly FakeBackupStore _store = new();
    private readonly RecordingBackupListener _listener = new();
    private readonly BackupCommands _commands;
    private int _restored;

    public BackupCommandsTests()
    {
        _commands = new BackupCommands(_store, _listener, new ManualTimeProvider(s_now));
        _commands.Restored += (_, _) => _restored++;
    }

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    [Fact]
    public async Task AnExportGivesTheSummaryAndItsOutcome()
    {
        BackupResult<BackupSummary> result = await _commands.ExportAsync(Stream.Null, PASSWORD, Cancel);

        Assert.True(result.Succeeded);
        Assert.Equal(s_now, result.Value!.CreatedAt);
        Assert.Equal(["exported encrypted=True workouts=2"], _listener.Events);
    }

    [Fact]
    public async Task AShortPasswordNeverReachesTheStore()
    {
        _ = await Assert.ThrowsAsync<ArgumentException>(() => _commands.ExportAsync(Stream.Null, "seven77", Cancel));

        Assert.Empty(_store.Calls);
    }

    [Theory]
    [InlineData(BackupFailure.StorageFull)]
    [InlineData(BackupFailure.StoreFailed)]
    public async Task AnExportFailureGivesItsCategory(BackupFailure failure)
    {
        _store.ExportFailure = failure;

        BackupResult<BackupSummary> result = await _commands.ExportAsync(Stream.Null, password: null, Cancel);

        Assert.False(result.Succeeded);
        Assert.Equal(failure, result.Failure);
        Assert.Equal(["export failed " + failure], _listener.Events);
    }

    [Fact]
    public async Task AWrongPasswordKeepsTheStagedFileForAnotherTry()
    {
        _store.IsEncrypted = true;
        _store.Password = PASSWORD;
        StagedBackup staged = (await StageAsync()).Value!;

        BackupResult<BackupContents> wrong = await _commands.OpenAsync(staged, "correct horse 8", Cancel);
        BackupResult<BackupContents> right = await _commands.OpenAsync(staged, PASSWORD, Cancel);

        Assert.Equal(BackupFailure.WrongPassword, wrong.Failure);
        Assert.True(right.Succeeded);
        Assert.True(right.Value!.Summary.IsEncrypted);
        Assert.Contains(staged.Id, _store.Staged);
        Assert.Equal(["check failed WrongPassword"], _listener.Events);
    }

    [Theory]
    [InlineData(BackupFailure.NotABackup)]
    [InlineData(BackupFailure.Damaged)]
    [InlineData(BackupFailure.TooLarge)]
    [InlineData(BackupFailure.NewerVersion)]
    [InlineData(BackupFailure.InvalidContent)]
    public async Task AnInvalidFileIsDeletedAndGivesItsCategory(BackupFailure failure)
    {
        _store.OpenFailure = failure;
        StagedBackup staged = (await StageAsync()).Value!;

        BackupResult<BackupContents> result = await _commands.OpenAsync(staged, password: null, Cancel);

        Assert.Equal(failure, result.Failure);
        Assert.Empty(_store.Staged);
        Assert.Equal(["check failed " + failure], _listener.Events);
    }

    [Fact]
    public async Task AFileThatCannotBeCopiedGivesItsCategory()
    {
        _store.StageFailure = BackupFailure.TooLarge;

        BackupResult<StagedBackup> result = await StageAsync();

        Assert.Equal(BackupFailure.TooLarge, result.Failure);
        Assert.Equal(["check failed TooLarge"], _listener.Events);
    }

    [Fact]
    public async Task ARestoreDeletesTheStagedFileAndAsksForASync()
    {
        (StagedBackup staged, RestorePreview preview) = await PreviewAsync(RestoreMode.Replace);

        BackupFailure failure = await _commands.RestoreAsync(staged, RestorePlanner.Resolve(preview, new Dictionary<RecordKey, ConflictChoice>()), Cancel);

        Assert.Equal(BackupFailure.None, failure);
        Assert.Empty(_store.Staged);
        Assert.Equal(1, _restored);
        Assert.Equal(["restored Replace written=1 deleted=1"], _listener.Events);
    }

    [Theory]
    [InlineData(BackupFailure.WorkoutOpen)]
    [InlineData(BackupFailure.Changed)]
    [InlineData(BackupFailure.StorageFull)]
    [InlineData(BackupFailure.StoreFailed)]
    public async Task ARestoreFailureKeepsTheStagedFileAndAsksForNoSync(BackupFailure failure)
    {
        (StagedBackup staged, RestorePreview preview) = await PreviewAsync(RestoreMode.Merge);
        _store.RestoreFailure = failure;

        BackupFailure result = await _commands.RestoreAsync(staged, RestorePlanner.Resolve(preview, new Dictionary<RecordKey, ConflictChoice>()), Cancel);

        Assert.Equal(failure, result);
        Assert.Contains(staged.Id, _store.Staged);
        Assert.Equal(0, _restored);
        Assert.Equal(["restore failed " + failure], _listener.Events);
    }

    [Fact]
    public async Task APreviewThatCannotReadThePhoneGivesItsCategory()
    {
        _store.ReadFailure = BackupFailure.StoreFailed;
        StagedBackup staged = (await StageAsync()).Value!;
        BackupContents contents = (await _commands.OpenAsync(staged, password: null, Cancel)).Value!;

        BackupResult<RestorePreview> result = await _commands.PreviewAsync(contents, RestoreMode.Merge, Cancel);

        Assert.Equal(BackupFailure.StoreFailed, result.Failure);
        Assert.Equal(["check failed StoreFailed"], _listener.Events);
    }

    [Fact]
    public async Task ACancelDeletesTheStagedFile()
    {
        StagedBackup staged = (await StageAsync()).Value!;

        _commands.Discard(staged);

        Assert.Empty(_store.Staged);
        Assert.Empty(_listener.Events);
    }

    [Theory]
    [InlineData(RestoreRecovery.None, new string[0])]
    [InlineData(RestoreRecovery.NotApplied, new[] { "recovered NotApplied" })]
    [InlineData(RestoreRecovery.Completed, new[] { "recovered Completed" })]
    [InlineData(RestoreRecovery.RolledBack, new[] { "recovered RolledBack" })]
    public async Task TheLaunchCheckReportsOnlyAnInterruptedRestore(RestoreRecovery recovery, string[] events)
    {
        _store.Recovery = recovery;

        Assert.Equal(recovery, await _commands.RecoverAsync(Cancel));
        Assert.Equal(events, _listener.Events);
    }

    [Fact]
    public async Task ALaunchCheckThatFailsIsReported()
    {
        _store.RecoverFailure = BackupFailure.StoreFailed;

        Assert.Equal(RestoreRecovery.Failed, await _commands.RecoverAsync(Cancel));
        Assert.Equal(["recovered Failed"], _listener.Events);
    }

    [Theory]
    [InlineData("seven77", "seven77", PasswordCheck.TooShort)]
    [InlineData("eight888", "eight889", PasswordCheck.Different)]
    [InlineData("eight888", "eight888", PasswordCheck.Valid)]
    [InlineData("café 1234", "café 1234", PasswordCheck.Valid)]
    [InlineData("ééééééé", "ééééééé", PasswordCheck.TooShort)]
    public void APasswordNeedsEightCharactersTypedTwice(string password, string repeat, PasswordCheck check)
    {
        Assert.Equal(check, BackupPassword.Check(password, repeat));
    }

    private Task<BackupResult<StagedBackup>> StageAsync()
    {
        return _commands.StageAsync(new MemoryStream([1, 2, 3]), Cancel);
    }

    private async Task<(StagedBackup Staged, RestorePreview Preview)> PreviewAsync(RestoreMode mode)
    {
        _store.Contents = _store.Contents with { Digest = Digests.Empty with { Workouts = [new WorkoutDigest(s_fromFile, 1, "file", s_now)] } };
        _store.Local = Digests.Empty with { Workouts = [new WorkoutDigest(s_onPhone, 1, "phone", s_now)] };
        StagedBackup staged = (await StageAsync().ConfigureAwait(false)).Value!;
        BackupContents contents = (await _commands.OpenAsync(staged, password: null, Cancel).ConfigureAwait(false)).Value!;
        return (staged, (await _commands.PreviewAsync(contents, mode, Cancel).ConfigureAwait(false)).Value!);
    }
}

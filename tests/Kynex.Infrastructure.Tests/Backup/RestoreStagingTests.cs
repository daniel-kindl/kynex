using System;
using System.IO;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Infrastructure.Backup;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

public sealed class RestoreStagingTests : IDisposable
{
    private readonly RestoreHarness _phone = new();

    [Fact]
    public async Task AnEncryptedFileNeedsItsPassword()
    {
        using TemporaryDatabase source = new();
        SqliteWorkoutStore store = BackupFiles.Open(source);
        await BackupHistory.FillAsync(store);
        byte[] file;
        MemoryStream output = new();
        await using (output.ConfigureAwait(false))
        {
            _ = await BackupFiles.Backup(store).ExportAsync(output, BackupFiles.Now, "correct horse 7", TestContext.Current.CancellationToken);
            file = output.ToArray();
        }

        SqliteBackupStore backup = _phone.Backup();
        StagedBackup staged = await backup.StageAsync(new MemoryStream(file), TestContext.Current.CancellationToken);

        BackupException missing = await Assert.ThrowsAsync<BackupException>(() => backup.OpenAsync(staged, password: null, TestContext.Current.CancellationToken));
        BackupException wrong = await Assert.ThrowsAsync<BackupException>(() => backup.OpenAsync(staged, "correct horse 8", TestContext.Current.CancellationToken));
        BackupContents contents = await backup.OpenAsync(staged, "correct horse 7", TestContext.Current.CancellationToken);

        Assert.True(staged.IsEncrypted);
        Assert.Equal(BackupFailure.WrongPassword, missing.Failure);
        Assert.Equal(BackupFailure.WrongPassword, wrong.Failure);
        Assert.True(contents.Summary.IsEncrypted);
        Assert.Equal(2, contents.Digest.Workouts.Count);
    }

    [Fact]
    public async Task AFileLargerThanTheLimitIsNotCopied()
    {
        SqliteBackupStore backup = new(_phone.Store(), _phone.WorkFolder, BackupLimits.Default with { FileBytes = 10 }, static _ => RestoreFault.None);

        BackupException failure = await Assert.ThrowsAsync<BackupException>(() => backup.StageAsync(new MemoryStream(new byte[11]), TestContext.Current.CancellationToken));

        Assert.Equal(BackupFailure.TooLarge, failure.Failure);
        Assert.Empty(Directory.EnumerateFiles(_phone.WorkFolder));
    }

    [Fact]
    public async Task ADiscardDeletesTheStagedFile()
    {
        SqliteBackupStore backup = _phone.Backup();
        StagedBackup staged = await backup.StageAsync(new MemoryStream(await BackupFiles.ExportFixtureAsync()), TestContext.Current.CancellationToken);

        backup.Discard(staged);

        Assert.Empty(Directory.EnumerateFiles(_phone.WorkFolder));
    }

    public void Dispose()
    {
        _phone.Dispose();
    }
}

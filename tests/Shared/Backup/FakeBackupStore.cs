using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Backup;

namespace Kynex.Tests;

/// <summary>A backup store that gives set contents and fails with a set category at a set step.</summary>
internal sealed class FakeBackupStore : IBackupStore
{
    public static readonly DateTimeOffset CreatedAt = new(2026, 3, 1, 8, 0, 0, TimeSpan.Zero);

    public static BackupSummary Summary { get; } = new(CreatedAt, 1, 20, new BackupCounts(2, 8, 1, 1, 2), IsEncrypted: false);

    public BackupContents Contents { get; set; } = new(Summary, new HistoryDigest([], [], [], [], Settings: null));

    public HistoryDigest Local { get; set; } = new([], [], [], [], Settings: null);

    public bool IsEncrypted { get; set; }

    public string? Password { get; set; }

    public BackupFailure ExportFailure { get; set; }

    public BackupFailure StageFailure { get; set; }

    public BackupFailure OpenFailure { get; set; }

    public BackupFailure ReadFailure { get; set; }

    public BackupFailure RestoreFailure { get; set; }

    public RestoreRecovery Recovery { get; set; }

    public BackupFailure RecoverFailure { get; set; }

    public List<string> Calls { get; } = [];

    public HashSet<Guid> Staged { get; } = [];

    public RestorePlan? Restored { get; private set; }

    public Task<BackupSummary> ExportAsync(Stream output, DateTimeOffset createdAt, string? password, CancellationToken cancellationToken)
    {
        Calls.Add(password is null ? "export" : "export encrypted");
        Fail(ExportFailure);
        output.WriteByte(1);
        return Task.FromResult(Summary with { CreatedAt = createdAt, IsEncrypted = password is not null });
    }

    public Task ExportDatabaseAsync(Stream output, CancellationToken cancellationToken)
    {
        Calls.Add("export database");
        Fail(ExportFailure);
        output.WriteByte(1);
        return Task.CompletedTask;
    }

    public Task<StagedBackup> StageAsync(Stream file, CancellationToken cancellationToken)
    {
        Calls.Add("stage");
        Fail(StageFailure);
        StagedBackup staged = new(Guid.NewGuid(), IsEncrypted);
        _ = Staged.Add(staged.Id);
        return Task.FromResult(staged);
    }

    public Task<BackupContents> OpenAsync(StagedBackup staged, string? password, CancellationToken cancellationToken)
    {
        Calls.Add("open");
        if (staged.IsEncrypted && !string.Equals(password, Password, StringComparison.Ordinal))
        {
            throw new BackupException(BackupFailure.WrongPassword, "The password is wrong.");
        }

        Fail(OpenFailure);
        return Task.FromResult(Contents with { Summary = Contents.Summary with { IsEncrypted = staged.IsEncrypted } });
    }

    public Task<HistoryDigest> ReadLocalAsync(CancellationToken cancellationToken)
    {
        Calls.Add("read local");
        Fail(ReadFailure);
        return Task.FromResult(Local);
    }

    public Task RestoreAsync(StagedBackup staged, RestorePlan plan, DateTimeOffset now, CancellationToken cancellationToken)
    {
        Calls.Add("restore " + plan.Mode);
        Fail(RestoreFailure);
        Restored = plan;
        return Task.CompletedTask;
    }

    public void Discard(StagedBackup staged)
    {
        Calls.Add("discard");
        _ = Staged.Remove(staged.Id);
    }

    public Task<RestoreRecovery> RecoverAsync(CancellationToken cancellationToken)
    {
        Calls.Add("recover");
        Fail(RecoverFailure);
        return Task.FromResult(Recovery);
    }

    private static void Fail(BackupFailure failure)
    {
        if (failure != BackupFailure.None)
        {
            throw new BackupException(failure, "A test made the step fail.");
        }
    }
}

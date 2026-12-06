using System;
using System.IO;
using System.Threading.Tasks;
using Kynex.Core.HealthSync;
using Kynex.Infrastructure.Backup;
using Kynex.Infrastructure.HealthSync;
using Kynex.Infrastructure.Tests.HealthSync;
using Microsoft.Extensions.Logging;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

/// <summary>
/// AC-035 and the ownership-safe sync of #19: a store that Android system backup brought from another phone gets its
/// Health Connect sync state reset, so the new phone writes its own records with the same identifiers. The same
/// installation and an update from an older version keep their state.
/// </summary>
public sealed class StoreInstallationTests : IDisposable
{
    private readonly HealthSyncTestStore _phone = new();

    private string OldMarker => Path.Combine(Path.GetDirectoryName(_phone.Database.Path)!, "old-phone", "installation-id");

    private string NewMarker => Path.Combine(Path.GetDirectoryName(_phone.Database.Path)!, "new-phone", "installation-id");

    public void Dispose()
    {
        _phone.Dispose();
    }

    [Fact]
    public void TheFirstCheckTakesTheIdentifierOfThisInstallation()
    {
        Assert.False(StoreInstallation.Check(_phone.Store.Open(), OldMarker));

        Assert.True(File.Exists(OldMarker));
        Assert.Equal(1, _phone.Database.Scalar($"SELECT count(*) FROM store_installation WHERE installation_id = '{File.ReadAllText(OldMarker)}'"));
        Assert.False(StoreInstallation.Check(_phone.Store.Open(), OldMarker));
    }

    [Fact]
    public async Task AnUpdateFromAnOlderVersionKeepsTheSyncState()
    {
        await ExportAsync();
        string before = Dump();

        Assert.False(StoreInstallation.Check(_phone.Store.Open(), OldMarker));

        Assert.Equal(before, Dump());
    }

    [Fact]
    public async Task AStoreFromAnotherPhoneGetsItsSyncStateReset()
    {
        _ = StoreInstallation.Check(_phone.Store.Open(), OldMarker);
        await ExportAsync();
        _phone.Database.Execute("UPDATE health_sync_state SET change_token = 'old-token', connected_utc = '2026-12-01T00:00:00Z';");
        _phone.Database.Execute("INSERT INTO health_import VALUES ('com.other.app', 0, 'other-1', NULL, '2026-12-01T00:00:00Z', '2026-12-01T00:30:00Z', NULL, 0, '2026-12-01T00:30:00Z');");

        Assert.True(StoreInstallation.Check(_phone.Store.Open(), NewMarker));

        Assert.Equal(0, _phone.Database.Scalar("SELECT count(*) FROM health_export WHERE exported_revision <> 0 OR deleted <> 0"));
        Assert.Equal(0, _phone.Database.Scalar("SELECT count(*) FROM health_import"));
        Assert.Equal(0, _phone.Database.Scalar("SELECT count(*) FROM health_sync_state WHERE change_token IS NOT NULL OR connected_utc IS NOT NULL"));
        Assert.False(StoreInstallation.Check(_phone.Store.Open(), NewMarker));
    }

    [Fact]
    public async Task TheNewPhoneGetsEachWorkoutOnceAndOnlyKynexRecordsAreDeleted()
    {
        _ = StoreInstallation.Check(_phone.Store.Open(), OldMarker);
        Guid kept = await FinishAsync();
        Guid deleted = await FinishAsync();
        _ = await _phone.RunAsync();
        _ = await _phone.Store.Sessions().DeleteAsync(deleted, TestContext.Current.CancellationToken);
        FakeHealthPlatform newPhone = new();
        newPhone.Write(FakeHealthPlatform.Session("com.other.app", "other-1", HealthSyncTestStore.T0, TimeSpan.FromMinutes(30)));

        Assert.True(StoreInstallation.Check(_phone.Store.Open(), NewMarker));
        using (HealthConnectSync sync = new(newPhone, new SqliteHealthSyncStore(_phone.Store.Open()), _phone.Clock, _phone.Listener))
        {
            _ = await sync.RunAsync(force: false, TestContext.Current.CancellationToken);
            _ = await sync.RunAsync(force: false, TestContext.Current.CancellationToken);
        }

        Assert.Equal(HealthSyncTestStore.Ids(kept, 0), newPhone.OwnedIds());
        Assert.Contains(newPhone.Calls, static call => call.StartsWith("delete kynex-session-", StringComparison.Ordinal));
        Assert.Equal(1, newPhone.Writes);
    }

    [Fact]
    public void TheResetIsLogged()
    {
        CollectingLogger<BackupLog> logger = new();

        new BackupLog(logger).OnInstallationChanged();

        LogEntry entry = Assert.Single(logger.Entries);
        Assert.Equal(86, entry.EventId.Id);
        Assert.Equal(LogLevel.Warning, entry.Level);
        Assert.Empty(entry.FieldNames);
    }

    [Fact]
    public void AFailedCheckLogsOnlyTheTypeOfTheFailure()
    {
        CollectingLogger<BackupLog> logger = new();

        new BackupLog(logger).OnInstallationCheckFailed(new IOException("/data/user/0/marker-path/installation-id"));

        LogEntry entry = Assert.Single(logger.Entries);
        Assert.Equal(87, entry.EventId.Id);
        Assert.Equal(["ExceptionType"], entry.FieldNames);
        Assert.DoesNotContain("marker", entry.AllText, StringComparison.Ordinal);
    }

    private async Task<Guid> FinishAsync()
    {
        Guid id = (await _phone.Store.Sessions().StartAsync(TestContext.Current.CancellationToken).ConfigureAwait(false)).Session!.Id;
        _phone.Clock.Advance(TimeSpan.FromMinutes(5));
        _ = await _phone.Store.Sessions().CompleteAsync(id, TestContext.Current.CancellationToken).ConfigureAwait(false);
        return id;
    }

    private async Task ExportAsync()
    {
        _ = await FinishAsync().ConfigureAwait(false);
        _ = await _phone.RunAsync().ConfigureAwait(false);
        Assert.Equal(1, _phone.Database.Scalar("SELECT count(*) FROM health_export WHERE exported_revision > 0"));
    }

    private string Dump()
    {
        return _phone.Database.Dump("health_export", "health_queue", "health_sync_state", "health_import");
    }
}

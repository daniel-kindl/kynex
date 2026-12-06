using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Core.HealthSync;
using Kynex.Infrastructure.HealthSync;
using Kynex.Infrastructure.Storage;
using Kynex.Infrastructure.Tests.HealthSync;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

public sealed class RestoreHealthSyncTests : IDisposable
{
    private readonly HealthSyncTestStore _phone = new();
    private readonly TemporaryDatabase _oldPhone = new();

    [Fact]
    public async Task ARestoreOnANewPhoneWritesNoDuplicateAndDeletesNoRecordOfAnotherApp()
    {
        SqliteWorkoutStore oldStore = BackupFiles.Open(_oldPhone);
        await BackupHistory.FillAsync(oldStore);
        await SyncAsync(oldStore);
        _phone.Platform.Write(FakeHealthPlatform.Session("com.other.app", "other-1", BackupHistory.Start, TimeSpan.FromMinutes(30)));
        string[] owned = _phone.Platform.OwnedIds();
        byte[] file = await BackupFiles.ExportAsync(oldStore);

        await RestoreAsync(file, RestoreMode.Merge);
        _ = await _phone.RunAsync();

        Assert.Equal(owned, _phone.Platform.OwnedIds(), StringComparer.Ordinal);
        Assert.DoesNotContain(_phone.Platform.Calls, static call => call.StartsWith("delete", StringComparison.Ordinal));
    }

    [Fact]
    public async Task AReplaceDeletesOnlyTheRecordsOfTheWorkoutThatItDeletes()
    {
        Guid localOnly = BackupHistory.Fixed(0x44444444, 1);
        _ = await _phone.Store.Open().UpdateAsync("fill local", unit =>
        {
            unit.Save(FixtureWorkouts.Strength(localOnly, revision: 1));
            return true;
        }, TestContext.Current.CancellationToken);
        _ = await _phone.RunAsync();
        _phone.Platform.Write(FakeHealthPlatform.Session("com.other.app", "other-1", BackupHistory.Start, TimeSpan.FromMinutes(30)));
        SqliteWorkoutStore oldStore = BackupFiles.Open(_oldPhone);
        await BackupHistory.FillAsync(oldStore);

        await RestoreAsync(await BackupFiles.ExportAsync(oldStore), RestoreMode.Replace);
        _ = await _phone.RunAsync();

        string deleted = Assert.Single(_phone.Platform.Calls, static call => call.StartsWith("delete", StringComparison.Ordinal));
        Assert.Equal("delete " + string.Join(' ', HealthSyncTestStore.Ids(localOnly, 0)), deleted);
        Assert.Equal(
            [.. HealthSyncTestStore.Ids(BackupHistory.StrengthId, 0).Concat(HealthSyncTestStore.Ids(BackupHistory.CardioId, 1)).Order(StringComparer.Ordinal)],
            _phone.Platform.OwnedIds().Order(StringComparer.Ordinal),
            StringComparer.Ordinal);
    }

    [Fact]
    public async Task AWorkoutThatTheFileReplacesGetsANewVersionWithTheSameRecordIdentifiers()
    {
        _ = await _phone.Store.Open().UpdateAsync("fill local", static unit =>
        {
            unit.Save(FixtureWorkouts.Strength(BackupHistory.StrengthId, revision: 7));
            return true;
        }, TestContext.Current.CancellationToken);
        _ = await _phone.RunAsync();
        SqliteWorkoutStore oldStore = BackupFiles.Open(_oldPhone);
        await BackupHistory.FillAsync(oldStore);
        _ = await oldStore.UpdateAsync("change", static unit =>
        {
            unit.Save(FixtureWorkouts.WithNotes(BackupHistory.StrengthId, 4, "Changed on the old phone"));
            return true;
        }, TestContext.Current.CancellationToken);

        await RestoreAsync(await BackupFiles.ExportAsync(oldStore), RestoreMode.Replace);
        _ = await _phone.RunAsync();

        OwnedHealthRecord record = _phone.Platform.Owned.Values.Single(static record => string.Equals(record.Key.ClientRecordId, HealthSyncTestStore.Ids(BackupHistory.StrengthId, 0)[0], StringComparison.Ordinal));
        Assert.Equal(8, record.Version);
    }

    public void Dispose()
    {
        _phone.Dispose();
        _oldPhone.Dispose();
    }

    private async Task SyncAsync(SqliteWorkoutStore store)
    {
        using HealthConnectSync sync = new(_phone.Platform, new SqliteHealthSyncStore(store), _phone.Clock, _phone.Listener);
        _ = await sync.RunAsync(force: false, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    private Task RestoreAsync(byte[] file, RestoreMode mode)
    {
        return RestoreHarness.RestoreIntoAsync(_phone.Store.Open(), file, mode);
    }
}

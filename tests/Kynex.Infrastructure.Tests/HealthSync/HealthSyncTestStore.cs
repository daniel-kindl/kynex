using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.Core.HealthSync;
using Kynex.Infrastructure.HealthSync;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.HealthSync;

/// <summary>A test database with a fake Health Connect. Each run opens the store and the sync again, as a new process does.</summary>
internal sealed class HealthSyncTestStore : IDisposable
{
    public static readonly DateTimeOffset T0 = new(2026, 12, 5, 6, 0, 0, TimeSpan.Zero);

    public HealthSyncTestStore()
    {
        Store = new TestStore(Database, Logger, Clock);
    }

    public TemporaryDatabase Database { get; } = new();

    public CollectingLogger<SqliteWorkoutStore> Logger { get; } = new();

    public ManualTimeProvider Clock { get; } = new(T0);

    public FakeHealthPlatform Platform { get; } = new();

    public RecordingHealthListener Listener { get; } = new();

    public TestStore Store { get; }

    public static string[] Ids(Guid sessionId, int heartRateRecords)
    {
        return [.. HealthRecordMapping.Keys(sessionId, heartRateRecords).Select(static key => key.ClientRecordId)];
    }

    public HealthConnectSync NewSync()
    {
        return new HealthConnectSync(Platform, new SqliteHealthSyncStore(Store.Open()), Clock, Listener);
    }

    public async Task<HealthSyncStatus> RunAsync()
    {
        using HealthConnectSync sync = NewSync();
        return await sync.RunAsync(force: false, TestContext.Current.CancellationToken).ConfigureAwait(false);
    }

    public void Dispose()
    {
        Database.Dispose();
    }
}

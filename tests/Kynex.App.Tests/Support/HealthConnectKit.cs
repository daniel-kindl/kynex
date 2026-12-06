using System.Threading.Tasks;
using Kynex.Core.HealthSync;
using Kynex.Infrastructure.HealthSync;
using Kynex.Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;

namespace Kynex.App.Tests.Support;

/// <summary>A fake Health Connect, the sync on the store of the workspace and a fake permission request.</summary>
internal sealed class HealthConnectKit
{
    public HealthConnectKit(TestWorkspace workspace)
    {
        Store = new SqliteHealthSyncStore(SqliteWorkoutStore.Open(workspace.StorePath, NullLogger<SqliteWorkoutStore>.Instance));
        Sync = new HealthConnectSync(Platform, Store, workspace.Clock, Listener);
        Access = new FakeHealthAccess(Platform);
        workspace.UseHealthConnect(new HealthConnectServices(Sync, Store, Access));
    }

    public FakeHealthPlatform Platform { get; } = new();

    public RecordingHealthListener Listener { get; } = new();

    public SqliteHealthSyncStore Store { get; }

    public HealthConnectSync Sync { get; }

    public FakeHealthAccess Access { get; }

    public Task<HealthSyncStatus> RunAsync()
    {
        return Sync.RunAsync(force: false, TestWorkspace.Cancel);
    }
}

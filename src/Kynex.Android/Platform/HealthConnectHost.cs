using System;
using Kynex.App;
using Kynex.Core.HealthSync;
using Kynex.Core.Training;
using Kynex.Infrastructure.HealthSync;
using Kynex.Infrastructure.Storage;

namespace Kynex.Android.Platform;

/// <summary>
/// Creates the Health Connect sync of the process and owns its permission request. The sync uses the wall clock of the
/// device for its retry times. It watches the workout commands and runs in the background, so a local command never
/// waits for it.
/// </summary>
internal static class HealthConnectHost
{
    /// <summary>Gets the Health Connect permission request of the process. The activity attaches itself.</summary>
    public static ActivityHealthConnectAccess Access { get; } = new();

    /// <summary>Gets the log of the Health Connect sync.</summary>
    public static HealthSyncLog Log { get; } = new(new AndroidLogger<HealthSyncLog>());

    /// <summary>Gets the sync of the process. The process owns it until the process ends.</summary>
    public static HealthConnectSync? Sync { get; private set; }

    /// <summary>Creates the sync and starts the first sync in the background.</summary>
    /// <param name="store">The store of the process.</param>
    /// <param name="sessions">The workout commands that the sync watches.</param>
    /// <returns>The Health Connect services of the screens.</returns>
    public static HealthConnectServices Create(SqliteWorkoutStore store, WorkoutSessionCommands sessions)
    {
        SqliteHealthSyncStore syncStore = new(store);
        Sync = new HealthConnectSync(new HealthConnectRecordSync(global::Android.App.Application.Context), syncStore, TimeProvider.System, Log);
        Sync.Watch(sessions);
        Sync.RequestSync();
        return new HealthConnectServices(Sync, syncStore, Access);
    }

    /// <summary>Reports the result of a permission request to the Health Connect request when the code is its code.</summary>
    /// <param name="requestCode">The request code of the permission result.</param>
    /// <returns>True when the request code belongs to the Health Connect request.</returns>
    public static bool Answered(int requestCode)
    {
        if (requestCode != ActivityHealthConnectAccess.REQUEST_CODE)
        {
            return false;
        }

        Access.Answered();
        return true;
    }
}

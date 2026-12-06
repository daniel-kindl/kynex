using System;
using Kynex.Core.HealthSync;

namespace Kynex.App;

/// <summary>
/// What the screens use of Health Connect. The Android host always creates it. On a phone where Health Connect is not
/// available, the sync reports the unavailable state.
/// </summary>
/// <param name="sync">The sync of the process.</param>
/// <param name="store">The sync state, for the imported sessions in History.</param>
/// <param name="access">Asks for the Health Connect permissions.</param>
public sealed class HealthConnectServices(HealthConnectSync sync, IHealthSyncStore store, IHealthConnectAccess access)
{
    /// <summary>Gets the sync of the process.</summary>
    public HealthConnectSync Sync { get; } = sync ?? throw new ArgumentNullException(nameof(sync));

    /// <summary>Gets the sync state.</summary>
    public IHealthSyncStore Store { get; } = store ?? throw new ArgumentNullException(nameof(store));

    /// <summary>Gets the permission request for Health Connect.</summary>
    public IHealthConnectAccess Access { get; } = access ?? throw new ArgumentNullException(nameof(access));
}

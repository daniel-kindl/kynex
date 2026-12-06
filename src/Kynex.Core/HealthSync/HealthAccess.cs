namespace Kynex.Core.HealthSync;

/// <summary>What the sync can use now: Health Connect itself and the granted permissions.</summary>
/// <param name="IsAvailable">True when Health Connect is available on the device.</param>
/// <param name="Granted">The granted permissions. None when Health Connect is not available.</param>
public sealed record HealthAccess(bool IsAvailable, HealthPermissions Granted);

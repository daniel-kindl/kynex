namespace Kynex.Core.HealthSync;

/// <summary>
/// A Health Connect record that Kynex writes. Health Connect keeps one record per client record ID. It replaces the
/// record only when the version is higher, so a repeated write of the same version changes nothing (invariant 9).
/// </summary>
/// <param name="Key">The kind and the stable client record ID.</param>
/// <param name="Version">The client record version: the local revision of the workout.</param>
public abstract record OwnedHealthRecord(OwnedRecordKey Key, long Version);

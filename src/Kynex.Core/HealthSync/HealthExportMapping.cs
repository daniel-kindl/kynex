using System;

namespace Kynex.Core.HealthSync;

/// <summary>
/// What Kynex knows about its records of one workout in Health Connect: the ownership mapping (HC-001 step 4).
/// </summary>
/// <param name="SessionId">The workout.</param>
/// <param name="ExportedRevision">
/// The last revision that Health Connect confirmed: a written workout or a deletion. It is 0 before the first confirmed
/// write.
/// </param>
/// <param name="HeartRateRecords">
/// The largest number of heart rate records of the workout that can be in Health Connect. Kynex raises it before a write,
/// so a delete after a crash still finds each record.
/// </param>
/// <param name="Deleted">True when Health Connect confirmed the deletion of each record of the workout.</param>
public sealed record HealthExportMapping(Guid SessionId, long ExportedRevision, int HeartRateRecords, bool Deleted);

using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.HealthSync;

/// <summary>
/// The Health Connect port. The Android host adapts it to the platform client. A method reports each failure as a
/// <see cref="HealthFailure"/> and throws only <see cref="System.OperationCanceledException"/> when the token cancels it.
/// The port writes and deletes only Kynex-owned records, through their client record IDs (HC-001 step 4).
/// </summary>
public interface IHealthRecordSync
{
    /// <summary>Reads whether Health Connect is available and which permissions the user granted.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The access. When Health Connect is not available, no permission is granted.</returns>
    Task<HealthAccess> GetAccessAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Writes records. For each client record ID, Health Connect keeps one record. It replaces the record only when the
    /// version is higher, so a repeated write of a version changes nothing.
    /// </summary>
    /// <param name="records">The records.</param>
    /// <param name="cancellationToken">Cancels the write.</param>
    /// <returns><see cref="HealthFailure.None"/> when Health Connect stored each record, else the failure.</returns>
    Task<HealthFailure> UpsertAsync(IReadOnlyList<OwnedHealthRecord> records, CancellationToken cancellationToken);

    /// <summary>Deletes Kynex-owned records by their keys. A key with no record is not a failure.</summary>
    /// <param name="keys">The keys.</param>
    /// <param name="cancellationToken">Cancels the delete.</param>
    /// <returns><see cref="HealthFailure.None"/> when no record with one of the keys is left, else the failure.</returns>
    Task<HealthFailure> DeleteAsync(IReadOnlyList<OwnedRecordKey> keys, CancellationToken cancellationToken);
}

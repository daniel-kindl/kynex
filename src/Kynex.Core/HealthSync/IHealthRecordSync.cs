using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.HealthSync;

/// <summary>
/// The Health Connect port. The Android host adapts it to the platform client. A method reports each failure as a
/// <see cref="HealthFailure"/> and throws only <see cref="OperationCanceledException"/> when the token cancels it.
/// The port writes and deletes only Kynex-owned records, through their client record IDs (HC-001 step 4). It only reads
/// the records of other apps.
/// </summary>
public interface IHealthRecordSync
{
    /// <summary>Gets the package of Kynex, so the import can skip the records that Kynex wrote.</summary>
    string OwnPackage { get; }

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

    /// <summary>Gets a change token for exercise sessions. A later read of the changes starts at this point.</summary>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The token, or the failure.</returns>
    Task<HealthChangeToken> GetChangeTokenAsync(CancellationToken cancellationToken);

    /// <summary>Reads one page of the exercise session changes after a change token.</summary>
    /// <param name="token">The change token.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page. <see cref="HealthFailure.TokenExpired"/> when Health Connect no longer has the changes of the token.</returns>
    Task<HealthChangesPage> ReadChangesAsync(string token, CancellationToken cancellationToken);

    /// <summary>Reads one page of the exercise sessions that end after a time.</summary>
    /// <param name="from">The start of the read window.</param>
    /// <param name="pageToken">The token of the page, or null for the first page.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The page.</returns>
    Task<HealthSessionsPage> ReadSessionsAsync(DateTimeOffset from, string? pageToken, CancellationToken cancellationToken);
}

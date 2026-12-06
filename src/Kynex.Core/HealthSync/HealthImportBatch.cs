using System.Collections.Generic;

namespace Kynex.Core.HealthSync;

/// <summary>The changes of one import step, which the store commits in one transaction with the next change token.</summary>
/// <param name="Upserted">The projections to write. A projection with the same identity is replaced.</param>
/// <param name="DeletedRecordIds">The record IDs of the deleted sessions. Their projections are removed.</param>
/// <param name="ChangeToken">The change token after these changes.</param>
/// <param name="HistoryLimited">True when the imported history can miss older changes.</param>
/// <param name="FullReadWindow">
/// The read window of a complete full read, or null for a change page. The store removes each projection whose start is
/// in this window, from its start up to its end, and that <paramref name="Upserted"/> does not have.
/// </param>
public sealed record HealthImportBatch(
    IReadOnlyList<ImportedSession> Upserted,
    IReadOnlyList<string> DeletedRecordIds,
    string ChangeToken,
    bool HistoryLimited,
    HealthInterval? FullReadWindow = null);

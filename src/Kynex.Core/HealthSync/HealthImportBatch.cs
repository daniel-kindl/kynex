using System.Collections.Generic;

namespace Kynex.Core.HealthSync;

/// <summary>The changes of one import step, which the store commits in one transaction with the next change token.</summary>
/// <param name="Upserted">The projections to write. A projection with the same identity is replaced.</param>
/// <param name="DeletedRecordIds">The record IDs of the deleted sessions. Their projections are removed.</param>
/// <param name="ChangeToken">The change token after these changes.</param>
/// <param name="HistoryLimited">True when the imported history can miss older changes.</param>
public sealed record HealthImportBatch(
    IReadOnlyList<ImportedSession> Upserted,
    IReadOnlyList<string> DeletedRecordIds,
    string ChangeToken,
    bool HistoryLimited);

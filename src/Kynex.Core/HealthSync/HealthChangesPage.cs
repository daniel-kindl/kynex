using System.Collections.Generic;

namespace Kynex.Core.HealthSync;

/// <summary>One page of the exercise session changes after a change token.</summary>
/// <param name="Failure">The failure of the read, or none. A failed read has no changes and no next token.</param>
/// <param name="Upserted">The sessions that an app wrote or changed, from any app.</param>
/// <param name="DeletedRecordIds">The record IDs of the deleted sessions. Only these prove a deletion.</param>
/// <param name="NextToken">The token after this page, or null when the read failed.</param>
/// <param name="HasMore">True when more changes follow after the next token.</param>
public sealed record HealthChangesPage(
    HealthFailure Failure,
    IReadOnlyList<ExternalExerciseSession> Upserted,
    IReadOnlyList<string> DeletedRecordIds,
    string? NextToken,
    bool HasMore)
{
    /// <summary>Gives a failed page.</summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The page, with no changes.</returns>
    public static HealthChangesPage Failed(HealthFailure failure)
    {
        return new HealthChangesPage(failure, [], [], NextToken: null, HasMore: false);
    }
}

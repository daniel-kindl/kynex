using System.Collections.Generic;

namespace Kynex.Core.HealthSync;

/// <summary>One page of a full read of the exercise sessions in a time range.</summary>
/// <param name="Failure">The failure of the read, or none. A failed read has no sessions.</param>
/// <param name="Sessions">The sessions of this page, from any app.</param>
/// <param name="NextPageToken">The token of the next page, or null after the last page.</param>
public sealed record HealthSessionsPage(HealthFailure Failure, IReadOnlyList<ExternalExerciseSession> Sessions, string? NextPageToken)
{
    /// <summary>Gives a failed page.</summary>
    /// <param name="failure">The failure.</param>
    /// <returns>The page, with no sessions.</returns>
    public static HealthSessionsPage Failed(HealthFailure failure)
    {
        return new HealthSessionsPage(failure, [], NextPageToken: null);
    }
}

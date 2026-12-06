namespace Kynex.Core.HealthSync;

/// <summary>The result of a request for a change token for exercise sessions.</summary>
/// <param name="Failure">The failure of the request, or none.</param>
/// <param name="Token">The token, or null when the request failed.</param>
public sealed record HealthChangeToken(HealthFailure Failure, string? Token);

namespace Kynex.Core.HealthSync;

/// <summary>The stored state of the import.</summary>
/// <param name="ChangeToken">The change token after the last committed import, or null before the first import.</param>
/// <param name="HistoryLimited">True after a full read in place of an expired token. Older changes can be missing.</param>
/// <param name="Projections">The number of imported sessions.</param>
public sealed record HealthImportSnapshot(string? ChangeToken, bool HistoryLimited, int Projections);

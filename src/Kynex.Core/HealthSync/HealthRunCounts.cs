namespace Kynex.Core.HealthSync;

/// <summary>The counts of one sync run, for the diagnostics. They hold no record ID and no health data.</summary>
/// <param name="Exported">The workouts whose records Health Connect confirmed.</param>
/// <param name="Deleted">The deleted workouts whose records Health Connect removed.</param>
public sealed record HealthRunCounts(int Exported, int Deleted);

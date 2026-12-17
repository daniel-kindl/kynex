namespace Kynex.Core.Backup;

/// <summary>The number of records of each kind in a backup file.</summary>
/// <param name="Workouts">The completed workouts.</param>
/// <param name="HeartRateEntries">The heart rate ledger entries of all workouts.</param>
/// <param name="Tombstones">The tombstones of deleted workouts.</param>
/// <param name="Routines">The routines.</param>
/// <param name="CustomExercises">The custom exercises.</param>
public sealed record BackupCounts(int Workouts, long HeartRateEntries, int Tombstones, int Routines, int CustomExercises);

using System.Collections.Generic;

namespace Kynex.Core.Training;

/// <summary>The deletions of workouts inside one store transaction.</summary>
public interface IWorkoutTombstoneUnit
{
    /// <summary>
    /// Deletes a workout and each of its rows, also its heart rate ledger, and keeps the tombstone. The store then
    /// refuses a new workout with the same identifier.
    /// </summary>
    /// <param name="tombstone">The tombstone of the workout.</param>
    void Delete(WorkoutTombstone tombstone);

    /// <summary>Reads each tombstone, the oldest deletion first.</summary>
    /// <returns>The tombstones.</returns>
    IReadOnlyList<WorkoutTombstone> ListTombstones();
}

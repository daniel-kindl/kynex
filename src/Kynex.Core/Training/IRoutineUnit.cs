using System;
using System.Collections.Generic;

namespace Kynex.Core.Training;

/// <summary>The routines inside one store transaction.</summary>
public interface IRoutineUnit
{
    /// <summary>Finds a routine.</summary>
    /// <param name="routineId">The routine identifier.</param>
    /// <returns>The routine, or null when the store has no such routine.</returns>
    Routine? FindRoutine(Guid routineId);

    /// <summary>Reads each routine, in name order without regard to case.</summary>
    /// <returns>The routines.</returns>
    IReadOnlyList<Routine> ListRoutines();

    /// <summary>Writes a routine in this transaction, with its activities and targets.</summary>
    /// <param name="routine">The routine.</param>
    void SaveRoutine(Routine routine);

    /// <summary>Deletes a routine in this transaction, with its activities and targets.</summary>
    /// <param name="routineId">The routine identifier.</param>
    void DeleteRoutine(Guid routineId);
}

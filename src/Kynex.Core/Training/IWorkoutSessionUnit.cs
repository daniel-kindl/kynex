using System;
using System.Collections.Generic;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;

namespace Kynex.Core.Training;

/// <summary>
/// The workout sessions, the routines, and the custom exercises inside one store transaction. One
/// transaction can read an exercise and record it in a session, or start a session from a routine.
/// </summary>
public interface IWorkoutSessionUnit : IExerciseCatalogUnit, IRoutineUnit, IRestDefaultsUnit, ITimedSetUnit, IDisplaySettingsUnit, IHeartRateUnit, IWorkoutTombstoneUnit, IZoneUnit, IHeartRateSummaryUnit
{
    /// <summary>Finds a session.</summary>
    /// <param name="sessionId">The session identifier.</param>
    /// <returns>The session, or null when the store has no such session.</returns>
    WorkoutSession? Find(Guid sessionId);

    /// <summary>Finds the session that is active or paused.</summary>
    /// <returns>The open session, or null when no session is open.</returns>
    WorkoutSession? FindOpen();

    /// <summary>Reads each completed session, the newest start first.</summary>
    /// <returns>The completed sessions.</returns>
    IReadOnlyList<WorkoutSession> ListCompleted();

    /// <summary>Reads the summary of each completed session, in the order of <see cref="ListCompleted"/>, with no sets and no heart rate.</summary>
    /// <returns>The summaries.</returns>
    IReadOnlyList<WorkoutSummary> ListCompletedSummaries();

    /// <summary>Finds the completed session with the newest start: the first session of <see cref="ListCompleted"/>.</summary>
    /// <returns>The session, or null when no session is completed.</returns>
    WorkoutSession? FindNewestCompleted();

    /// <summary>
    /// Reads the values of the working sets of an exercise in the newest completed session that has a working set of it
    /// (R5). A warm-up set is left out. An activity is the same exercise when it has the identifier of the snapshot, else
    /// the built-in key, else the same name and measurement form. A discarded or open session does not count.
    /// </summary>
    /// <param name="exercise">The exercise.</param>
    /// <returns>The values in set order, or an empty list when no completed session has a working set of the exercise.</returns>
    IReadOnlyList<SetMeasurement> FindLastTimeSets(ExerciseSnapshot exercise);

    /// <summary>Reads the same sets as <see cref="FindLastTimeSets"/>, with the start of their workout.</summary>
    /// <param name="exercise">The exercise.</param>
    /// <returns>The sets and the start, or null when no completed session has a working set of the exercise.</returns>
    LastTimeSets? FindLastTime(ExerciseSnapshot exercise);

    /// <summary>
    /// Reads each working set of an exercise in the completed sessions (R11). It matches the exercise as
    /// <see cref="FindLastTimeSets"/> does. A warm-up set is left out.
    /// </summary>
    /// <param name="exercise">The exercise.</param>
    /// <returns>The sets, the oldest session first, in the order of the session.</returns>
    IReadOnlyList<ExerciseSet> ReadExerciseSets(ExerciseSnapshot exercise);

    /// <summary>
    /// Counts the working sets of each strength exercise in each completed session (R11). An exercise without a working
    /// set is left out.
    /// </summary>
    /// <returns>The counts, the oldest session first.</returns>
    IReadOnlyList<ActivitySetCount> ReadSetCounts();

    /// <summary>Lists the completed sessions that have a cardio activity of a type (R11).</summary>
    /// <param name="type">The cardio type.</param>
    /// <returns>The session identifiers, the oldest session first. Each session comes once.</returns>
    IReadOnlyList<Guid> ListCompletedWithCardio(CardioType type);

    /// <summary>
    /// Writes the session, its active periods, its activities, its sets and their targets in this transaction. The
    /// stored session becomes equal to the given session: the save deletes each stored activity, set and target that
    /// the given session does not have. Pass only a session that is new, or that this unit read.
    /// </summary>
    /// <param name="session">The session.</param>
    void Save(WorkoutSession session);
}

using System;
using System.Collections.Generic;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;
using Kynex.Core.Schedule;

namespace Kynex.Core.Training;

/// <summary>
/// The workout sessions, the routines, the custom exercises and the weekly schedule inside one store transaction. One
/// transaction can read an exercise and record it in a session, or start a session from a routine.
/// </summary>
public interface IWorkoutSessionUnit : IExerciseCatalogUnit, IRoutineUnit, IRestDefaultsUnit, IDisplaySettingsUnit, IHeartRateUnit, IWorkoutTombstoneUnit, IScheduleUnit, IZoneUnit, IHeartRateSummaryUnit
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

    /// <summary>Reads each completed session that starts at or after an instant, the newest start first.</summary>
    /// <param name="since">The earliest start.</param>
    /// <returns>The sessions.</returns>
    IReadOnlyList<WorkoutSession> ListCompletedSince(DateTimeOffset since);

    /// <summary>
    /// Reads each set of the activities of an exercise in the completed sessions, the warm-up sets too. It reads only those
    /// sets, so the personal records of an exercise do not read each of its workouts (AC-008, AC-039).
    /// </summary>
    /// <param name="exercise">The exercise. It matches as its <see cref="ExerciseKey"/> does.</param>
    /// <returns>The sets, in no fixed order.</returns>
    IReadOnlyList<ExerciseSet> ListCompletedSetsOf(ExerciseSnapshot exercise);

    /// <summary>Finds the completed session with the newest start: the first session of <see cref="ListCompleted"/>.</summary>
    /// <returns>The session, or null when no session is completed.</returns>
    WorkoutSession? FindNewestCompleted();

    /// <summary>
    /// Writes the session, its active periods, its activities, its sets and their targets in this transaction. The
    /// stored session becomes equal to the given session: the save deletes each stored activity, set and target that
    /// the given session does not have. Pass only a session that is new, or that this unit read.
    /// </summary>
    /// <param name="session">The session.</param>
    void Save(WorkoutSession session);
}

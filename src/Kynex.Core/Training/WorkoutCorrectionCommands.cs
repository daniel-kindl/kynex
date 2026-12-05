using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Training;

/// <summary>
/// The commands that correct a completed workout from History (R-011). Each command is one correction: it commits
/// atomically and adds one to the local revision of the workout. A command on a workout that is not completed gives
/// <see cref="SessionCommandOutcome.InvalidState"/> and changes nothing. A correction never changes the heart rate
/// ledger (invariant 3).
/// </summary>
public sealed class WorkoutCorrectionCommands
{
    private const string NOTES = "correct-notes";
    private const string TIMES = "correct-times";
    private const string ADD_ACTIVITY = "correct-add-activity";
    private const string ADD_CARDIO_ACTIVITY = "correct-add-cardio-activity";
    private const string REMOVE_ACTIVITY = "correct-remove-activity";
    private const string MOVE_ACTIVITY = "correct-move-activity";
    private const string ADD_SET = "correct-add-set";
    private const string SET_VALUES = "correct-set-values";
    private const string REMOVE_SET = "correct-remove-set";
    private const string CARDIO = "correct-cardio";

    private readonly WorkoutSessionCommands _sessions;
    private readonly TimeProvider _timeProvider;

    /// <summary>Creates the commands.</summary>
    /// <param name="sessions">The session commands that run each command in the store.</param>
    /// <param name="timeProvider">The clock.</param>
    internal WorkoutCorrectionCommands(WorkoutSessionCommands sessions, TimeProvider timeProvider)
    {
        _sessions = sessions;
        _timeProvider = timeProvider;
    }

    /// <summary>Replaces the notes of a completed workout. The text is trimmed. An empty text removes the notes.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="notes">The new notes, or null for no notes.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result. Notes longer than <see cref="WorkoutSession.MaxNotesLength"/> give <see cref="SessionCommandOutcome.NotesTooLong"/>.</returns>
    public Task<SessionCommandResult> ReplaceNotesAsync(Guid sessionId, string? notes, CancellationToken cancellationToken)
    {
        return CorrectAsync(NOTES, sessionId, session => session.ReplaceNotes(notes), cancellationToken);
    }

    /// <summary>
    /// Moves the start and the end of a completed workout. The new start moves each active period, set time and cardio
    /// period by the same time, so the pauses stay. The new end is the end of the last active period. The workout takes
    /// the UTC offset of the new start.
    /// </summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="start">The new start, with the UTC offset of the local time.</param>
    /// <param name="end">The new end.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>
    /// The result. An end after the current time, an end at or before the start, or an end at or before the start of the
    /// last active period gives <see cref="SessionCommandOutcome.InvalidTime"/>.
    /// </returns>
    public Task<SessionCommandResult> MoveTimesAsync(Guid sessionId, DateTimeOffset start, DateTimeOffset end, CancellationToken cancellationToken)
    {
        return CorrectAsync(
            TIMES,
            sessionId,
            session => end > _timeProvider.GetUtcNow() ? SessionChange.InvalidTime : session.MoveTimes(start, end),
            cancellationToken);
    }

    /// <summary>Adds a forgotten strength activity at the end of a completed workout. The activity keeps a snapshot of the exercise.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="activityId">The stable identifier of the new activity.</param>
    /// <param name="exerciseId">The identifier of a built-in or custom exercise that is not archived.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> AddActivityAsync(Guid sessionId, Guid activityId, Guid exerciseId, CancellationToken cancellationToken)
    {
        return _sessions.RunAsync(
            ADD_ACTIVITY,
            unit =>
            {
                WorkoutSession? session = unit.Find(sessionId);
                if (session is null)
                {
                    return new SessionCommandResult(SessionCommandOutcome.NotFound, Session: null);
                }

                ExerciseDefinition? exercise = BuiltInExercises.Find(exerciseId) ?? unit.FindCustomExercise(exerciseId);
                return exercise switch
                {
                    null => new SessionCommandResult(SessionCommandOutcome.UnknownExercise, session),
                    { IsArchived: true } => new SessionCommandResult(SessionCommandOutcome.ArchivedExercise, session),
                    _ => Correct(unit, session, edit => edit.AddActivity(activityId, exercise)),
                };
            },
            cancellationToken);
    }

    /// <summary>Adds a forgotten cardio activity at the end of a completed workout. All its values start absent.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="activityId">The stable identifier of the new activity.</param>
    /// <param name="type">The kind of cardio.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The cardio type is not defined.</exception>
    public Task<SessionCommandResult> AddCardioActivityAsync(Guid sessionId, Guid activityId, CardioType type, CancellationToken cancellationToken)
    {
        return Enum.IsDefined(type)
            ? CorrectAsync(ADD_CARDIO_ACTIVITY, sessionId, session => session.AddCardioActivity(activityId, type), cancellationToken)
            : throw new ArgumentOutOfRangeException(nameof(type), type, "The cardio type is not defined.");
    }

    /// <summary>Removes an activity and its sets from a completed workout.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="activityId">The activity to remove.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> RemoveActivityAsync(Guid sessionId, Guid activityId, CancellationToken cancellationToken)
    {
        return CorrectAsync(REMOVE_ACTIVITY, sessionId, session => session.RemoveActivity(activityId), cancellationToken);
    }

    /// <summary>Moves an activity of a completed workout to a new position.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="activityId">The activity to move.</param>
    /// <param name="position">The new zero-based position.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> MoveActivityAsync(Guid sessionId, Guid activityId, int position, CancellationToken cancellationToken)
    {
        return CorrectAsync(MOVE_ACTIVITY, sessionId, session => session.MoveActivity(activityId, position), cancellationToken);
    }

    /// <summary>
    /// Adds a forgotten set to a strength activity of a completed workout. The set gets the end of the workout as its
    /// completion time. No rest starts.
    /// </summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="activityId">The activity of the set.</param>
    /// <param name="setId">The stable identifier of the new set.</param>
    /// <param name="measurement">The values of the set, in the measurement form of the activity.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> AddSetAsync(Guid sessionId, Guid activityId, Guid setId, SetMeasurement measurement, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(measurement);
        return CorrectAsync(
            ADD_SET,
            sessionId,
            session => session.EndedAt is { } end ? session.RecordSet(activityId, new WorkingSet(setId, measurement, end)) : SessionChange.InvalidState,
            cancellationToken);
    }

    /// <summary>Corrects the values of a set of a completed workout. The set keeps its identifier and its completion time.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="setId">The set to correct.</param>
    /// <param name="measurement">The corrected values, in the measurement form of the activity.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> CorrectSetAsync(Guid sessionId, Guid setId, SetMeasurement measurement, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(measurement);
        return CorrectAsync(SET_VALUES, sessionId, session => session.CorrectSet(setId, measurement), cancellationToken);
    }

    /// <summary>Removes a set from a completed workout.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="setId">The set to remove.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> RemoveSetAsync(Guid sessionId, Guid setId, CancellationToken cancellationToken)
    {
        return CorrectAsync(REMOVE_SET, sessionId, session => session.RemoveSet(setId), cancellationToken);
    }

    /// <summary>
    /// Replaces the values of a cardio activity of a completed workout. A null value is absent. The cardio type and the
    /// cardio period do not change.
    /// </summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="activityId">The cardio activity.</param>
    /// <param name="distance">The distance, or null when absent.</param>
    /// <param name="resistance">The resistance level, or null when absent.</param>
    /// <param name="averageHeartRate">The average heart rate, or null when absent.</param>
    /// <param name="peakHeartRate">The peak heart rate, or null when absent.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> RecordCardioAsync(
        Guid sessionId,
        Guid activityId,
        Distance? distance,
        Resistance? resistance,
        HeartRateBpm? averageHeartRate,
        HeartRateBpm? peakHeartRate,
        CancellationToken cancellationToken)
    {
        return CorrectAsync(
            CARDIO,
            sessionId,
            session => session.RecordCardio(activityId, distance, resistance, averageHeartRate, peakHeartRate),
            cancellationToken);
    }

    private static SessionCommandResult Correct(IWorkoutSessionUnit unit, WorkoutSession session, Func<WorkoutSession, SessionChange> edit)
    {
        SessionChange change = session.Correct(edit);
        if (change == SessionChange.Applied)
        {
            unit.Save(session);
        }

        return new SessionCommandResult(WorkoutSessionCommands.ToOutcome(change), session);
    }

    private Task<SessionCommandResult> CorrectAsync(string operation, Guid sessionId, Func<WorkoutSession, SessionChange> edit, CancellationToken cancellationToken)
    {
        return _sessions.RunAsync(
            operation,
            unit => unit.Find(sessionId) is { } session ? Correct(unit, session, edit) : new SessionCommandResult(SessionCommandOutcome.NotFound, Session: null),
            cancellationToken);
    }
}

using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Training;

/// <summary>
/// The commands that change workout sessions. The UI and the Android recording service both use them.
/// A command reports <see cref="SessionCommandOutcome.Applied"/> only after the store committed the change.
/// </summary>
public sealed class WorkoutSessionCommands
{
    private const string START = "start";
    private const string START_FROM_ROUTINE = "start-from-routine";
    private const string REPEAT = "repeat";
    private const string PAUSE = "pause";
    private const string RESUME = "resume";
    private const string COMPLETE = "complete";
    private const string DISCARD = "discard";
    private const string ADD_ACTIVITY = "add-activity";
    private const string RECORD_SET = "record-set";
    private const string REMOVE_ACTIVITY = "remove-activity";
    private const string MOVE_ACTIVITY = "move-activity";
    private const string CORRECT_SET = "correct-set";
    private const string REMOVE_SET = "remove-set";
    private const string ADD_CARDIO_ACTIVITY = "add-cardio-activity";
    private const string RECORD_CARDIO = "record-cardio";
    private const string START_CARDIO = "start-cardio";
    private const string STOP_CARDIO = "stop-cardio";
    private const string ADJUST_REST = "adjust-rest";
    private const string SKIP_REST = "skip-rest";
    private const string LIST_COMPLETED = "list-completed";
    private const string DELETE = "delete";
    private const string LIST_TOMBSTONES = "list-tombstones";

    private readonly IWorkoutSessionRepository _repository;
    private readonly TimeProvider _timeProvider;
    private long _revision;

    /// <summary>Creates the commands.</summary>
    /// <param name="repository">The store of workout sessions.</param>
    /// <param name="timeProvider">The clock.</param>
    public WorkoutSessionCommands(IWorkoutSessionRepository repository, TimeProvider timeProvider)
    {
        ArgumentNullException.ThrowIfNull(repository);
        ArgumentNullException.ThrowIfNull(timeProvider);
        _repository = repository;
        _timeProvider = timeProvider;
        Corrections = new WorkoutCorrectionCommands(this, timeProvider);
    }

    /// <summary>
    /// Occurs after the store committed a change of a session, on the thread of the command. The UI and the recording
    /// service use it to show the same session. A handler must not throw and must not wait for a command.
    /// </summary>
    public event EventHandler<SessionChangedEventArgs>? Changed;

    /// <summary>
    /// Gets the number of session changes that these commands committed in this process. A screen compares it to see
    /// a change that another surface made, such as a pause from the notification.
    /// </summary>
    public long Revision => Interlocked.Read(ref _revision);

    /// <summary>
    /// Gets the commands that correct a completed workout. A committed correction also raises <see cref="Changed"/> and
    /// counts in <see cref="Revision"/>.
    /// </summary>
    public WorkoutCorrectionCommands Corrections { get; }

    /// <summary>Starts a new free workout session. When a session is active or paused, returns that session.</summary>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> StartAsync(CancellationToken cancellationToken)
    {
        return RunAsync(
            START,
            unit =>
            {
                WorkoutSession? open = unit.FindOpen();
                if (open is not null)
                {
                    return new SessionCommandResult(SessionCommandOutcome.AlreadyOpen, open);
                }

                DateTimeOffset now = _timeProvider.GetUtcNow();
                WorkoutSession session = WorkoutSession.CreateDraft(Guid.CreateVersion7(now));
                _ = session.Start(Local(now));
                unit.Save(session);
                return new SessionCommandResult(SessionCommandOutcome.Applied, session);
            },
            cancellationToken);
    }

    /// <summary>
    /// Starts a new workout session from a routine. The session gets the activities of the routine in order, each
    /// with its exercise snapshot and its targets, and new activity identifiers. A later change to the routine does
    /// not change the session. When a session is active or paused, returns that session.
    /// </summary>
    /// <param name="routineId">The routine identifier.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> StartFromRoutineAsync(Guid routineId, CancellationToken cancellationToken)
    {
        return RunAsync(
            START_FROM_ROUTINE,
            unit =>
            {
                WorkoutSession? open = unit.FindOpen();
                if (open is not null)
                {
                    return new SessionCommandResult(SessionCommandOutcome.AlreadyOpen, open);
                }

                Routine? routine = unit.FindRoutine(routineId);
                return routine is null
                    ? new SessionCommandResult(SessionCommandOutcome.UnknownRoutine, Session: null)
                    : StartWithActivities(unit, routine.Activities);
            },
            cancellationToken);
    }

    /// <summary>
    /// Starts a new workout session that repeats a completed session. The new session gets the activities of the
    /// completed session in order, with new identifiers, and the values of their recorded sets as targets. The
    /// completed session does not change. When a session is active or paused, returns that session.
    /// </summary>
    /// <param name="sessionId">The completed session to repeat.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> RepeatAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return RunAsync(
            REPEAT,
            unit =>
            {
                WorkoutSession? open = unit.FindOpen();
                if (open is not null)
                {
                    return new SessionCommandResult(SessionCommandOutcome.AlreadyOpen, open);
                }

                WorkoutSession? previous = unit.Find(sessionId);
                return previous switch
                {
                    null => new SessionCommandResult(SessionCommandOutcome.NotFound, Session: null),
                    { State: not WorkoutSessionState.Completed } => new SessionCommandResult(SessionCommandOutcome.InvalidState, previous),
                    _ => StartAsRepeat(unit, previous),
                };
            },
            cancellationToken);
    }

    /// <summary>Pauses an active session.</summary>
    /// <param name="sessionId">The session identifier.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> PauseAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return ChangeAsync(PAUSE, sessionId, (session, now) => session.Pause(now), cancellationToken);
    }

    /// <summary>Resumes a paused session.</summary>
    /// <param name="sessionId">The session identifier.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> ResumeAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return ChangeAsync(RESUME, sessionId, (session, now) => session.Resume(now), cancellationToken);
    }

    /// <summary>Completes an active or paused session.</summary>
    /// <param name="sessionId">The session identifier.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> CompleteAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return ChangeAsync(COMPLETE, sessionId, (session, now) => session.Complete(now), cancellationToken);
    }

    /// <summary>Discards a draft, active or paused session.</summary>
    /// <param name="sessionId">The session identifier.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> DiscardAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return ChangeAsync(DISCARD, sessionId, (session, now) => session.Discard(now), cancellationToken);
    }

    /// <summary>
    /// Adds a strength activity to a draft or active session. The command reads the exercise from the catalog
    /// in the same transaction, and the activity keeps a snapshot of it.
    /// </summary>
    /// <param name="sessionId">The session identifier.</param>
    /// <param name="activityId">The stable identifier of the new activity.</param>
    /// <param name="exerciseId">The identifier of a built-in or custom exercise.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> AddActivityAsync(Guid sessionId, Guid activityId, Guid exerciseId, CancellationToken cancellationToken)
    {
        return RunAsync(
            ADD_ACTIVITY,
            unit =>
            {
                WorkoutSession? session = unit.Find(sessionId);
                if (session is null)
                {
                    return new SessionCommandResult(SessionCommandOutcome.NotFound, Session: null);
                }

                ExerciseDefinition? exercise = BuiltInExercises.Find(exerciseId) ?? unit.FindCustomExercise(exerciseId);
                if (exercise is null)
                {
                    return new SessionCommandResult(SessionCommandOutcome.UnknownExercise, session);
                }

                if (exercise.IsArchived)
                {
                    return new SessionCommandResult(SessionCommandOutcome.ArchivedExercise, session);
                }

                SessionChange change = session.AddActivity(activityId, exercise);
                if (change == SessionChange.Applied)
                {
                    unit.Save(session);
                }

                return new SessionCommandResult(ToOutcome(change), session);
            },
            cancellationToken);
    }

    /// <summary>Adds a cardio activity at the end of a draft or active session. All its values start absent.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="activityId">The stable identifier of the new activity.</param>
    /// <param name="type">The kind of cardio.</param>
    /// <param name="cancellationToken">Cancels the wait for the store.</param>
    /// <returns>The outcome and the session.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The cardio type is not defined.</exception>
    public Task<SessionCommandResult> AddCardioActivityAsync(Guid sessionId, Guid activityId, CardioType type, CancellationToken cancellationToken)
    {
        return Enum.IsDefined(type)
            ? ChangeAsync(ADD_CARDIO_ACTIVITY, sessionId, (session, _) => session.AddCardioActivity(activityId, type), cancellationToken)
            : throw new ArgumentOutOfRangeException(nameof(type), type, "The cardio type is not defined.");
    }

    /// <summary>
    /// Records the values of a cardio activity in an active session. The values replace the values before. A null value
    /// is absent. A strength activity gives <see cref="SessionCommandOutcome.FormMismatch"/>.
    /// </summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="activityId">The cardio activity.</param>
    /// <param name="distance">The distance, or null when absent.</param>
    /// <param name="resistance">The resistance level, or null when absent.</param>
    /// <param name="cancellationToken">Cancels the wait for the store.</param>
    /// <returns>The outcome and the session.</returns>
    public Task<SessionCommandResult> RecordCardioAsync(
        Guid sessionId,
        Guid activityId,
        Distance? distance,
        Resistance? resistance,
        CancellationToken cancellationToken)
    {
        return RecordCardioAsync(sessionId, activityId, distance, resistance, averageHeartRate: null, peakHeartRate: null, cancellationToken);
    }

    /// <summary>
    /// Records the values of a cardio activity in an active session, with an optional heart rate summary that needs no
    /// sensor. The values replace the values before. A null value is absent. A strength activity gives
    /// <see cref="SessionCommandOutcome.FormMismatch"/>.
    /// </summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="activityId">The cardio activity.</param>
    /// <param name="distance">The distance, or null when absent.</param>
    /// <param name="resistance">The resistance level, or null when absent.</param>
    /// <param name="averageHeartRate">The average heart rate, or null when absent.</param>
    /// <param name="peakHeartRate">The peak heart rate, or null when absent.</param>
    /// <param name="cancellationToken">Cancels the wait for the store.</param>
    /// <returns>The outcome and the session.</returns>
    public Task<SessionCommandResult> RecordCardioAsync(
        Guid sessionId,
        Guid activityId,
        Distance? distance,
        Resistance? resistance,
        HeartRateBpm? averageHeartRate,
        HeartRateBpm? peakHeartRate,
        CancellationToken cancellationToken)
    {
        return ChangeAsync(
            RECORD_CARDIO,
            sessionId,
            (session, _) => session.RecordCardio(activityId, distance, resistance, averageHeartRate, peakHeartRate),
            cancellationToken);
    }

    /// <summary>Starts a cardio activity now, in an active session. A cardio activity starts once.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="activityId">The cardio activity.</param>
    /// <param name="cancellationToken">Cancels the wait for the store.</param>
    /// <returns>The outcome and the session.</returns>
    public Task<SessionCommandResult> StartCardioAsync(Guid sessionId, Guid activityId, CancellationToken cancellationToken)
    {
        return ChangeAsync(START_CARDIO, sessionId, (session, now) => session.StartCardio(activityId, now), cancellationToken);
    }

    /// <summary>Stops a running cardio activity now, in an active or paused session.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="activityId">The cardio activity.</param>
    /// <param name="cancellationToken">Cancels the wait for the store.</param>
    /// <returns>The outcome and the session.</returns>
    public Task<SessionCommandResult> StopCardioAsync(Guid sessionId, Guid activityId, CancellationToken cancellationToken)
    {
        return ChangeAsync(STOP_CARDIO, sessionId, (session, now) => session.StopCardio(activityId, now), cancellationToken);
    }

    /// <summary>Adds time to the current rest, or takes time away. The change affects only the current rest.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="change">The change in whole seconds. A negative change takes time away.</param>
    /// <param name="cancellationToken">Cancels the wait for the store.</param>
    /// <returns>The outcome and the session.</returns>
    /// <exception cref="ArgumentException">The change is not whole seconds.</exception>
    public Task<SessionCommandResult> AdjustRestAsync(Guid sessionId, TimeSpan change, CancellationToken cancellationToken)
    {
        RestTimer.RequireWholeSeconds(change, nameof(change));
        return ChangeAsync(ADJUST_REST, sessionId, (session, _) => session.AdjustRest(change), cancellationToken);
    }

    /// <summary>Ends the current rest before it finishes.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">Cancels the wait for the store.</param>
    /// <returns>The outcome and the session.</returns>
    public Task<SessionCommandResult> SkipRestAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return ChangeAsync(SKIP_REST, sessionId, (session, _) => session.SkipRest(), cancellationToken);
    }

    /// <summary>Removes an activity and its sets from a draft or active session.</summary>
    /// <param name="sessionId">The session identifier.</param>
    /// <param name="activityId">The activity to remove.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> RemoveActivityAsync(Guid sessionId, Guid activityId, CancellationToken cancellationToken)
    {
        return ChangeAsync(REMOVE_ACTIVITY, sessionId, (session, _) => session.RemoveActivity(activityId), cancellationToken);
    }

    /// <summary>Moves an activity of a draft or active session to a new position.</summary>
    /// <param name="sessionId">The session identifier.</param>
    /// <param name="activityId">The activity to move.</param>
    /// <param name="position">The new zero-based position of the activity.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> MoveActivityAsync(Guid sessionId, Guid activityId, int position, CancellationToken cancellationToken)
    {
        return ChangeAsync(MOVE_ACTIVITY, sessionId, (session, _) => session.MoveActivity(activityId, position), cancellationToken);
    }

    /// <summary>Corrects the values of a recorded set in an active session. The set keeps its identifier and its completion time.</summary>
    /// <param name="sessionId">The session identifier.</param>
    /// <param name="setId">The set to correct.</param>
    /// <param name="measurement">The corrected values, in the measurement form of the activity.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> CorrectSetAsync(Guid sessionId, Guid setId, SetMeasurement measurement, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(measurement);
        return ChangeAsync(CORRECT_SET, sessionId, (session, _) => session.CorrectSet(setId, measurement), cancellationToken);
    }

    /// <summary>Removes a recorded set from an active session.</summary>
    /// <param name="sessionId">The session identifier.</param>
    /// <param name="setId">The set to remove.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> RemoveSetAsync(Guid sessionId, Guid setId, CancellationToken cancellationToken)
    {
        return ChangeAsync(REMOVE_SET, sessionId, (session, _) => session.RemoveSet(setId), cancellationToken);
    }

    /// <summary>Records a working set in an active session. The set is acknowledged when the outcome is applied.</summary>
    /// <param name="sessionId">The session identifier.</param>
    /// <param name="activityId">The activity of the set.</param>
    /// <param name="setId">The stable identifier of the new set.</param>
    /// <param name="measurement">The values of the set, in the measurement form of the activity.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<SessionCommandResult> RecordSetAsync(
        Guid sessionId,
        Guid activityId,
        Guid setId,
        SetMeasurement measurement,
        CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(measurement);
        return RunAsync(
            RECORD_SET,
            unit => Apply(unit, sessionId, (session, now) => RecordSetAndStartRest(unit, session, activityId, new WorkingSet(setId, measurement, now))),
            cancellationToken);
    }

    /// <summary>
    /// Deletes a completed workout after the user confirmed it (R-013). The command removes the workout, its activities,
    /// its sets and its heart rate ledger, and keeps a tombstone with the next revision. It cannot be undone.
    /// </summary>
    /// <param name="sessionId">The workout.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>
    /// The result, with the workout as it was before the deletion. A workout that is not completed gives
    /// <see cref="SessionCommandOutcome.InvalidState"/>. A deleted workout gives <see cref="SessionCommandOutcome.NotFound"/>.
    /// </returns>
    public Task<SessionCommandResult> DeleteAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return RunAsync(
            DELETE,
            unit =>
            {
                WorkoutSession? session = unit.Find(sessionId);
                switch (session)
                {
                    case null:
                        return new SessionCommandResult(SessionCommandOutcome.NotFound, Session: null);
                    case { State: not WorkoutSessionState.Completed }:
                        return new SessionCommandResult(SessionCommandOutcome.InvalidState, session);
                    default:
                        unit.Delete(new WorkoutTombstone(sessionId, session.Revision + 1, _timeProvider.GetUtcNow()));
                        return new SessionCommandResult(SessionCommandOutcome.Applied, session);
                }
            },
            cancellationToken);
    }

    /// <summary>Reads each tombstone of a deleted workout, the oldest deletion first, for a backup and a Health Connect sync.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The tombstones.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<IReadOnlyList<WorkoutTombstone>> ListTombstonesAsync(CancellationToken cancellationToken)
    {
        return _repository.ReadAsync(LIST_TOMBSTONES, static unit => unit.ListTombstones(), cancellationToken);
    }

    /// <summary>Reads a session.</summary>
    /// <param name="sessionId">The session identifier.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The session, or null when the store has no such session.</returns>
    public Task<WorkoutSession?> FindAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return _repository.FindAsync(sessionId, cancellationToken);
    }

    /// <summary>Reads the session that is active or paused.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The open session, or null when no session is open.</returns>
    public Task<WorkoutSession?> FindOpenAsync(CancellationToken cancellationToken)
    {
        return _repository.FindOpenAsync(cancellationToken);
    }

    /// <summary>Reads each completed session, the newest start first, for History.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The completed sessions.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<IReadOnlyList<WorkoutSession>> ListCompletedAsync(CancellationToken cancellationToken)
    {
        return _repository.ReadAsync(LIST_COMPLETED, static unit => unit.ListCompleted(), cancellationToken);
    }

    /// <summary>Creates, starts and saves a session with activities that have targets, each with a new identifier.</summary>
    /// <param name="unit">The store unit.</param>
    /// <param name="activities">The routine activities, in order: each with its exercise snapshot, targets and rest override.</param>
    /// <returns>The result.</returns>
    private SessionCommandResult StartWithActivities(IWorkoutSessionUnit unit, IEnumerable<RoutineActivity> activities)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.CreateVersion7(now));
        foreach (RoutineActivity activity in activities)
        {
            RequireApplied(session.AddActivity(Guid.CreateVersion7(now), activity.Exercise, activity.Targets, activity.Rest));
        }

        RequireApplied(session.Start(Local(now)));
        unit.Save(session);
        return new SessionCommandResult(SessionCommandOutcome.Applied, session);
    }

    /// <summary>
    /// Starts a new session with the activities of a completed session, in order. A strength activity gets the values of
    /// its recorded sets as targets. A cardio activity gets the same cardio type and no values.
    /// </summary>
    /// <param name="unit">The store unit.</param>
    /// <param name="previous">The completed session.</param>
    /// <returns>The result with the new session.</returns>
    private SessionCommandResult StartAsRepeat(IWorkoutSessionUnit unit, WorkoutSession previous)
    {
        DateTimeOffset now = _timeProvider.GetUtcNow();
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.CreateVersion7(now));
        foreach (SessionActivity activity in previous.Activities)
        {
            RequireApplied(activity.IsCardio
                ? session.AddCardioActivity(Guid.CreateVersion7(now), activity.Cardio.Type)
                : session.AddActivity(Guid.CreateVersion7(now), activity.Exercise, [.. activity.Sets.Select(static set => set.Measurement)]));
        }

        RequireApplied(session.Start(Local(now)));
        unit.Save(session);
        return new SessionCommandResult(SessionCommandOutcome.Applied, session);
    }

    /// <summary>
    /// Records a set and starts the rest after it. The new rest ends a rest that still runs. The rest is the override of the
    /// routine activity, else the override of the exercise, else the global default (P-003).
    /// </summary>
    /// <param name="unit">The store unit, for the rest defaults.</param>
    /// <param name="session">The session.</param>
    /// <param name="activityId">The activity of the set.</param>
    /// <param name="set">The set, with the instant of the acknowledgment.</param>
    /// <returns>The result of the change.</returns>
    private static SessionChange RecordSetAndStartRest(IRestDefaultsUnit unit, WorkoutSession session, Guid activityId, WorkingSet set)
    {
        SessionChange change = session.RecordSet(activityId, set);
        if (change == SessionChange.Applied)
        {
            SessionActivity activity = session.Activities.First(candidate => candidate.Id == activityId);
            TimeSpan rest = activity.RoutineRest
                ?? (activity.Exercise?.ExerciseId is { } exerciseId ? unit.FindExerciseRest(exerciseId) : null)
                ?? unit.FindGlobalRest()
                ?? TrainingSettingsCommands.ShippedRestDefault;
            RequireApplied(session.StartRest(activityId, set.CompletedAt, rest));
        }

        return change;
    }

    /// <summary>Stops a command when a change that cannot fail did fail. The store then rolls the command back.</summary>
    /// <param name="change">The result of the change.</param>
    /// <exception cref="InvalidOperationException">The change did not apply.</exception>
    private static void RequireApplied(SessionChange change)
    {
        if (change != SessionChange.Applied)
        {
            throw new InvalidOperationException("A session refused a change that cannot fail: " + change + ".");
        }
    }

    /// <summary>Maps the result of a session change to the outcome of a command.</summary>
    /// <param name="change">The result of the change.</param>
    /// <returns>The outcome.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The result is not defined.</exception>
    internal static SessionCommandOutcome ToOutcome(SessionChange change)
    {
        return change switch
        {
            SessionChange.Applied => SessionCommandOutcome.Applied,
            SessionChange.InvalidState => SessionCommandOutcome.InvalidState,
            SessionChange.UnknownActivity => SessionCommandOutcome.UnknownActivity,
            SessionChange.DuplicateIdentifier => SessionCommandOutcome.DuplicateIdentifier,
            SessionChange.FormMismatch => SessionCommandOutcome.FormMismatch,
            SessionChange.InvalidPosition => SessionCommandOutcome.InvalidPosition,
            SessionChange.UnknownSet => SessionCommandOutcome.UnknownSet,
            SessionChange.InvalidActivityState => SessionCommandOutcome.InvalidActivityState,
            SessionChange.NoRest => SessionCommandOutcome.NoRest,
            SessionChange.InvalidTime => SessionCommandOutcome.InvalidTime,
            SessionChange.NotesTooLong => SessionCommandOutcome.NotesTooLong,
            _ => throw new ArgumentOutOfRangeException(nameof(change), change, message: null),
        };
    }

    /// <summary>
    /// Gets an instant in the local time of the device. A session keeps the UTC offset of its start, so History shows
    /// it in that offset also after a time zone change.
    /// </summary>
    /// <param name="instant">The instant.</param>
    /// <returns>The same instant with the local offset.</returns>
    private DateTimeOffset Local(DateTimeOffset instant)
    {
        return TimeZoneInfo.ConvertTime(instant, _timeProvider.LocalTimeZone);
    }

    private Task<SessionCommandResult> ChangeAsync(
        string operation,
        Guid sessionId,
        Func<WorkoutSession, DateTimeOffset, SessionChange> change,
        CancellationToken cancellationToken)
    {
        return RunAsync(operation, unit => Apply(unit, sessionId, change), cancellationToken);
    }

    private SessionCommandResult Apply(IWorkoutSessionUnit unit, Guid sessionId, Func<WorkoutSession, DateTimeOffset, SessionChange> change)
    {
        WorkoutSession? session = unit.Find(sessionId);
        if (session is null)
        {
            return new SessionCommandResult(SessionCommandOutcome.NotFound, Session: null);
        }

        SessionChange result = change(session, _timeProvider.GetUtcNow());
        if (result == SessionChange.Applied)
        {
            unit.Save(session);
        }

        return new SessionCommandResult(ToOutcome(result), session);
    }

    /// <summary>
    /// Runs a command in one store transaction. A store failure gives <see cref="SessionCommandOutcome.StoreFailed"/>.
    /// An applied change counts in <see cref="Revision"/> and raises <see cref="Changed"/>.
    /// </summary>
    /// <param name="operation">The operation name for the failure report.</param>
    /// <param name="work">The command.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    internal async Task<SessionCommandResult> RunAsync(
        string operation,
        Func<IWorkoutSessionUnit, SessionCommandResult> work,
        CancellationToken cancellationToken)
    {
        SessionCommandResult result;
        try
        {
            result = await _repository.UpdateAsync(operation, work, cancellationToken).ConfigureAwait(false);
        }
        catch (WorkoutStoreException)
        {
            return new SessionCommandResult(SessionCommandOutcome.StoreFailed, Session: null);
        }

        if (result is { Outcome: SessionCommandOutcome.Applied, Session: { } session })
        {
            _ = Interlocked.Increment(ref _revision);
            Changed?.Invoke(this, new SessionChangedEventArgs(session));
        }

        return result;
    }
}

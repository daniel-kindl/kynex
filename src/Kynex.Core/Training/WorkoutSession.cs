using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;
using System.IO;
using System.Linq;

namespace Kynex.Core.Training;

/// <summary>
/// One historical training occurrence. The session controls its state, its active time and its activities. In a
/// correction (<see cref="Correct"/>), a completed session also accepts the activity edits, the set edits and the
/// cardio values that an open session accepts.
/// </summary>
public sealed class WorkoutSession
{
    private const int MAX_NOTES_LENGTH = 2000;

    private static readonly TimeSpan s_maximumOffset = TimeSpan.FromHours(14);

    private readonly List<ActivePeriod> _activePeriods;
    private readonly List<SessionActivity> _activities;

    /// <summary>True while <see cref="Correct"/> runs its edit.</summary>
    private bool _correcting;

    private WorkoutSession(
        Guid id,
        WorkoutSessionState state,
        IEnumerable<ActivePeriod> activePeriods,
        IEnumerable<SessionActivity> activities)
    {
        Id = id;
        State = state;
        _activePeriods = [.. activePeriods];
        _activities = [.. activities];
    }

    /// <summary>Gets the stable identifier of the session.</summary>
    public Guid Id { get; }

    /// <summary>Gets the lifecycle state.</summary>
    public WorkoutSessionState State { get; private set; }

    /// <summary>Gets the periods in which the session was active, in order.</summary>
    public IReadOnlyList<ActivePeriod> ActivePeriods => _activePeriods;

    /// <summary>Gets the activities, in order.</summary>
    public IReadOnlyList<SessionActivity> Activities => _activities;

    /// <summary>Gets the rest timer after the last recorded set, or null when the session has none.</summary>
    public RestTimer? Rest { get; private set; }

    /// <summary>Gets a value indicating whether the session is active or paused.</summary>
    public bool IsOpen => State is WorkoutSessionState.Active or WorkoutSessionState.Paused;

    /// <summary>
    /// Gets the local revision (invariant 9). It is 1 for a new session. Each correction that applies adds one. A live
    /// change of an open session does not change it.
    /// </summary>
    public long Revision { get; private set; } = 1;

    /// <summary>Gets the notes of the workout, or null when it has none.</summary>
    public string? Notes { get; private set; }

    /// <summary>
    /// Gets the UTC offset of the local time at the start, or null for a draft and for a session that the store kept
    /// without an offset. History shows the dates and times of the workout in this offset (invariant 11).
    /// </summary>
    public TimeSpan? UtcOffset { get; private set; }

    /// <summary>Gets the first start, or null for a draft.</summary>
    public DateTimeOffset? StartedAt => _activePeriods.Count > 0 ? _activePeriods[0].Start : null;

    /// <summary>Gets the end of the last active period of a completed or discarded session, or null for a session that did not end.</summary>
    public DateTimeOffset? EndedAt => IsOpen || _activePeriods.Count == 0 ? null : _activePeriods[^1].End;

    /// <summary>Gets the largest number of characters of the notes.</summary>
    public static int MaxNotesLength => MAX_NOTES_LENGTH;

    private bool AcceptsActivityChanges => State is WorkoutSessionState.Draft or WorkoutSessionState.Active || _correcting;

    private bool AcceptsSetChanges => State == WorkoutSessionState.Active || _correcting;

    /// <summary>Creates a session in the draft state.</summary>
    /// <param name="id">The stable identifier of the session.</param>
    /// <returns>The draft session.</returns>
    public static WorkoutSession CreateDraft(Guid id)
    {
        return new(id, WorkoutSessionState.Draft, [], []);
    }

    /// <summary>Recreates a session from stored values. The values are not changed.</summary>
    /// <param name="id">The stable identifier of the session.</param>
    /// <param name="state">The lifecycle state.</param>
    /// <param name="activePeriods">The active periods, in order.</param>
    /// <param name="activities">The activities, in order.</param>
    /// <returns>The session.</returns>
    /// <exception cref="InvalidDataException">
    /// The state does not match the active periods, or an activity or set identifier occurs more than once.
    /// </exception>
    public static WorkoutSession Restore(
        Guid id,
        WorkoutSessionState state,
        IEnumerable<ActivePeriod> activePeriods,
        IEnumerable<SessionActivity> activities)
    {
        return Restore(id, state, activePeriods, activities, rest: null);
    }

    /// <summary>Restores a stored session with its rest timer.</summary>
    /// <param name="id">The stable identifier of the session.</param>
    /// <param name="state">The lifecycle state.</param>
    /// <param name="activePeriods">The active periods, in order.</param>
    /// <param name="activities">The activities, in order.</param>
    /// <param name="rest">The rest timer, or null when the session has none.</param>
    /// <returns>The session.</returns>
    /// <exception cref="InvalidDataException">
    /// The state does not match the active periods, an identifier occurs more than once, or the rest timer does not match
    /// the session.
    /// </exception>
    public static WorkoutSession Restore(
        Guid id,
        WorkoutSessionState state,
        IEnumerable<ActivePeriod> activePeriods,
        IEnumerable<SessionActivity> activities,
        RestTimer? rest)
    {
        return Restore(id, state, activePeriods, activities, rest, SessionMetadata.Initial);
    }

    /// <summary>Restores a stored session with its rest timer, its revision, its notes and its UTC offset.</summary>
    /// <param name="id">The stable identifier of the session.</param>
    /// <param name="state">The lifecycle state.</param>
    /// <param name="activePeriods">The active periods, in order.</param>
    /// <param name="activities">The activities, in order.</param>
    /// <param name="rest">The rest timer, or null when the session has none.</param>
    /// <param name="metadata">The revision, the notes and the UTC offset.</param>
    /// <returns>The session.</returns>
    /// <exception cref="InvalidDataException">
    /// The state does not match the active periods, an identifier occurs more than once, the rest timer does not match
    /// the session, or the revision, the notes or the offset are not valid.
    /// </exception>
    public static WorkoutSession Restore(
        Guid id,
        WorkoutSessionState state,
        IEnumerable<ActivePeriod> activePeriods,
        IEnumerable<SessionActivity> activities,
        RestTimer? rest,
        SessionMetadata metadata)
    {
        ArgumentNullException.ThrowIfNull(activePeriods);
        ArgumentNullException.ThrowIfNull(activities);
        ArgumentNullException.ThrowIfNull(metadata);
        if (!IsValid(metadata))
        {
            throw new InvalidDataException("The stored session has a revision, notes or a UTC offset that are not valid.");
        }
        WorkoutSession session = new(
            id,
            state,
            activePeriods,
            activities.Select(static activity => activity.IsCardio
                ? new SessionActivity(activity.Id, activity.Cardio, activity.CardioPeriod)
                : new SessionActivity(activity.Id, activity.Exercise, activity.Sets, activity.Targets, activity.RoutineRest)))
        {
            Rest = rest,
            Revision = metadata.Revision,
            Notes = metadata.Notes,
            UtcOffset = metadata.UtcOffset,
        };
        session.Validate();
        return session;
    }

    /// <summary>Starts a draft session. The session keeps the offset of the start as its <see cref="UtcOffset"/>.</summary>
    /// <param name="at">The instant of the start, with the UTC offset of the local time.</param>
    /// <returns>The result of the change.</returns>
    public SessionChange Start(DateTimeOffset at)
    {
        SessionChange change = Move(WorkoutSessionState.Draft, WorkoutSessionState.Active, at);
        if (change == SessionChange.Applied)
        {
            UtcOffset = at.Offset;
        }

        return change;
    }

    /// <summary>
    /// Corrects a completed session (R-011). While the edit runs, the activity and set edits accept the completed
    /// session, and <see cref="MoveTimes"/> and <see cref="ReplaceNotes"/> apply. When the edit applies, the revision
    /// goes up by one. After the edit, the completed session refuses the edits again.
    /// </summary>
    /// <param name="edit">The edit. It returns the result of its last change.</param>
    /// <returns>The result of the edit, or <see cref="SessionChange.InvalidState"/> when the session is not completed.</returns>
    public SessionChange Correct(Func<WorkoutSession, SessionChange> edit)
    {
        ArgumentNullException.ThrowIfNull(edit);
        if (State != WorkoutSessionState.Completed || _correcting)
        {
            return SessionChange.InvalidState;
        }

        SessionChange change;
        _correcting = true;
        try
        {
            change = edit(this);
        }
        finally
        {
            _correcting = false;
        }

        if (change == SessionChange.Applied)
        {
            Revision++;
        }

        return change;
    }

    /// <summary>
    /// Moves the times of a completed session in a correction. A new start moves the active periods, the set times and
    /// the cardio periods by the same time, so the pauses stay. The end becomes the end of the last active period. The
    /// set times and the cardio periods stay between the start and the end. The session takes the offset of the start.
    /// </summary>
    /// <param name="start">The new start, with the UTC offset of the local time.</param>
    /// <param name="end">The new end.</param>
    /// <returns>The result of the change.</returns>
    public SessionChange MoveTimes(DateTimeOffset start, DateTimeOffset end)
    {
        if (!_correcting || _activePeriods.Count == 0)
        {
            return SessionChange.InvalidState;
        }

        TimeSpan move = start - _activePeriods[0].Start;
        if (end <= start || end <= _activePeriods[^1].Start + move)
        {
            return SessionChange.InvalidTime;
        }

        int last = _activePeriods.Count - 1;
        for (int index = 0; index <= last; index++)
        {
            ActivePeriod period = _activePeriods[index];
            _activePeriods[index] = new ActivePeriod(period.Start + move, index == last ? end : period.End + move);
        }

        foreach (SessionActivity activity in _activities)
        {
            activity.MoveTimes(move, start, end);
        }

        UtcOffset = start.Offset;
        return SessionChange.Applied;
    }

    /// <summary>Replaces the notes of a completed session in a correction. The notes are trimmed. Whitespace is no notes.</summary>
    /// <param name="notes">The notes, or null for no notes.</param>
    /// <returns>The result of the change.</returns>
    public SessionChange ReplaceNotes(string? notes)
    {
        if (!_correcting)
        {
            return SessionChange.InvalidState;
        }

        string? trimmed = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        if (trimmed?.Length > MAX_NOTES_LENGTH)
        {
            return SessionChange.NotesTooLong;
        }

        Notes = trimmed;
        return SessionChange.Applied;
    }

    /// <summary>Pauses an active session.</summary>
    /// <param name="at">The UTC instant of the pause.</param>
    /// <returns>The result of the change.</returns>
    public SessionChange Pause(DateTimeOffset at)
    {
        return Move(WorkoutSessionState.Active, WorkoutSessionState.Paused, at);
    }

    /// <summary>Resumes a paused session.</summary>
    /// <param name="at">The UTC instant of the resume.</param>
    /// <returns>The result of the change.</returns>
    public SessionChange Resume(DateTimeOffset at)
    {
        return Move(WorkoutSessionState.Paused, WorkoutSessionState.Active, at);
    }

    /// <summary>Completes an active or paused session.</summary>
    /// <param name="at">The UTC instant of the completion.</param>
    /// <returns>The result of the change.</returns>
    public SessionChange Complete(DateTimeOffset at)
    {
        return IsOpen ? Finish(WorkoutSessionState.Completed, at) : SessionChange.InvalidState;
    }

    /// <summary>Discards a draft, active or paused session.</summary>
    /// <param name="at">The UTC instant of the discard.</param>
    /// <returns>The result of the change.</returns>
    public SessionChange Discard(DateTimeOffset at)
    {
        return IsOpen || State == WorkoutSessionState.Draft
            ? Finish(WorkoutSessionState.Discarded, at)
            : SessionChange.InvalidState;
    }

    /// <summary>Adds a strength activity to a draft or active session. The activity keeps a snapshot of the exercise.</summary>
    /// <param name="activityId">The stable identifier of the new activity.</param>
    /// <param name="exercise">The catalog exercise.</param>
    /// <returns>The result of the change.</returns>
    public SessionChange AddActivity(Guid activityId, ExerciseDefinition exercise)
    {
        ExerciseSnapshot snapshot = ExerciseSnapshot.Of(exercise);
        if (!AcceptsActivityChanges)
        {
            return SessionChange.InvalidState;
        }

        if (_activities.Exists(activity => activity.Id == activityId))
        {
            return SessionChange.DuplicateIdentifier;
        }

        _activities.Add(new SessionActivity(activityId, snapshot, []));
        return SessionChange.Applied;
    }

    /// <summary>
    /// Adds a strength activity with targets to a draft or active session: an exercise snapshot from a routine or an
    /// earlier session, with targets. The activity has no sets yet.
    /// </summary>
    /// <param name="activityId">The stable identifier of the new activity.</param>
    /// <param name="exercise">The snapshot of the exercise.</param>
    /// <param name="targets">The targets, in order, in the measurement form of the exercise.</param>
    /// <returns>The result of the change.</returns>
    public SessionChange AddActivity(Guid activityId, ExerciseSnapshot exercise, IEnumerable<SetMeasurement> targets)
    {
        return AddActivity(activityId, exercise, targets, routineRest: null);
    }

    /// <summary>Adds an activity with targets and the rest override of its routine activity.</summary>
    /// <param name="activityId">The stable identifier of the new activity.</param>
    /// <param name="exercise">The snapshot of the exercise.</param>
    /// <param name="targets">The targets, in order, in the measurement form of the exercise.</param>
    /// <param name="routineRest">The rest override of the routine activity, or null when it has none.</param>
    /// <returns>The result of the change.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The rest override is not whole seconds from zero to one day.</exception>
    public SessionChange AddActivity(Guid activityId, ExerciseSnapshot exercise, IEnumerable<SetMeasurement> targets, TimeSpan? routineRest)
    {
        RestTimer.RequireValidOrNone(routineRest, nameof(routineRest));

        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(targets);
        SetMeasurement[] values = [.. targets];
        if (!AcceptsActivityChanges)
        {
            return SessionChange.InvalidState;
        }

        if (_activities.Exists(activity => activity.Id == activityId))
        {
            return SessionChange.DuplicateIdentifier;
        }

        if (!SetMeasurement.AllHaveForm(values, exercise.Form))
        {
            return SessionChange.FormMismatch;
        }

        _activities.Add(new SessionActivity(activityId, exercise, [], values, routineRest));
        return SessionChange.Applied;
    }

    /// <summary>Adds a cardio activity at the end. All its values start absent.</summary>
    /// <param name="activityId">The stable identifier of the new activity.</param>
    /// <param name="type">The kind of cardio.</param>
    /// <returns>The result of the change.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The cardio type is not defined.</exception>
    public SessionChange AddCardioActivity(Guid activityId, CardioType type)
    {
        CardioEntry entry = new(type, distance: null, resistance: null);
        if (!AcceptsActivityChanges)
        {
            return SessionChange.InvalidState;
        }

        if (_activities.Exists(activity => activity.Id == activityId))
        {
            return SessionChange.DuplicateIdentifier;
        }

        _activities.Add(new SessionActivity(activityId, entry));
        return SessionChange.Applied;
    }

    /// <summary>
    /// Records the values of a cardio activity in an active session. The values replace the values before. A null
    /// value is absent.
    /// </summary>
    /// <param name="activityId">The identifier of the cardio activity.</param>
    /// <param name="distance">The distance, or null when absent.</param>
    /// <param name="resistance">The resistance level, or null when absent.</param>
    /// <returns>The result of the change. A strength activity gives <see cref="SessionChange.FormMismatch"/>.</returns>
    public SessionChange RecordCardio(Guid activityId, Distance? distance, Resistance? resistance)
    {
        return RecordCardio(activityId, distance, resistance, averageHeartRate: null, peakHeartRate: null);
    }

    /// <summary>
    /// Records the values of a cardio activity in an active session, with an optional heart rate summary. The values
    /// replace the values before. A null value is absent. No sensor or permission is needed.
    /// </summary>
    /// <param name="activityId">The identifier of the cardio activity.</param>
    /// <param name="distance">The distance, or null when absent.</param>
    /// <param name="resistance">The resistance level, or null when absent.</param>
    /// <param name="averageHeartRate">The average heart rate, or null when absent.</param>
    /// <param name="peakHeartRate">The peak heart rate, or null when absent.</param>
    /// <returns>The result of the change. A strength activity gives <see cref="SessionChange.FormMismatch"/>.</returns>
    public SessionChange RecordCardio(
        Guid activityId,
        Distance? distance,
        Resistance? resistance,
        HeartRateBpm? averageHeartRate,
        HeartRateBpm? peakHeartRate)
    {
        if (!AcceptsSetChanges)
        {
            return SessionChange.InvalidState;
        }

        SessionActivity? activity = _activities.Find(candidate => candidate.Id == activityId);
        if (activity is null)
        {
            return SessionChange.UnknownActivity;
        }

        if (!activity.IsCardio)
        {
            return SessionChange.FormMismatch;
        }

        activity.ReplaceCardio(new CardioEntry(activity.Cardio.Type, distance, resistance, averageHeartRate, peakHeartRate));
        return SessionChange.Applied;
    }

    /// <summary>Removes an activity and its sets from a draft or active session.</summary>
    /// <param name="activityId">The activity to remove.</param>
    /// <returns>The result of the change.</returns>
    public SessionChange RemoveActivity(Guid activityId)
    {
        if (!AcceptsActivityChanges)
        {
            return SessionChange.InvalidState;
        }

        int index = _activities.FindIndex(activity => activity.Id == activityId);
        if (index < 0)
        {
            return SessionChange.UnknownActivity;
        }

        _activities.RemoveAt(index);
        if (Rest?.ActivityId == activityId)
        {
            Rest = null;
        }

        return SessionChange.Applied;
    }

    /// <summary>Moves an activity of a draft or active session to a new position. The other activities keep their order.</summary>
    /// <param name="activityId">The activity to move.</param>
    /// <param name="position">The new zero-based position of the activity.</param>
    /// <returns>The result of the change.</returns>
    public SessionChange MoveActivity(Guid activityId, int position)
    {
        if (!AcceptsActivityChanges)
        {
            return SessionChange.InvalidState;
        }

        int index = _activities.FindIndex(activity => activity.Id == activityId);
        if (index < 0)
        {
            return SessionChange.UnknownActivity;
        }

        if (!OrderedItems.Contains(_activities, position))
        {
            return SessionChange.InvalidPosition;
        }

        OrderedItems.Move(_activities, index, position);
        return SessionChange.Applied;
    }

    /// <summary>
    /// Corrects the values of a recorded set in an active session. The set keeps its identifier and its completion time.
    /// </summary>
    /// <param name="setId">The set to correct.</param>
    /// <param name="measurement">The corrected values, in the measurement form of the activity.</param>
    /// <returns>The result of the change.</returns>
    public SessionChange CorrectSet(Guid setId, SetMeasurement measurement)
    {
        ArgumentNullException.ThrowIfNull(measurement);
        if (!AcceptsSetChanges)
        {
            return SessionChange.InvalidState;
        }

        if (!TryFindSet(setId, out SessionActivity? activity, out int index))
        {
            return SessionChange.UnknownSet;
        }

        if (measurement.Form != activity.Form)
        {
            return SessionChange.FormMismatch;
        }

        activity.Replace(index, activity.Sets[index] with { Measurement = measurement });
        return SessionChange.Applied;
    }

    /// <summary>Removes a recorded set from an active session. The other sets keep their order.</summary>
    /// <param name="setId">The set to remove.</param>
    /// <returns>The result of the change.</returns>
    public SessionChange RemoveSet(Guid setId)
    {
        if (!AcceptsSetChanges)
        {
            return SessionChange.InvalidState;
        }

        if (!TryFindSet(setId, out SessionActivity? activity, out int index))
        {
            return SessionChange.UnknownSet;
        }

        activity.RemoveAt(index);
        return SessionChange.Applied;
    }

    /// <summary>
    /// Gives the activities of this session for a new routine or a new session: each activity in order, with its exercise
    /// snapshot and the values of its recorded working sets as targets. A warm-up set is left out, because a target has no
    /// warm-up mark (AC-008). An activity with no working sets has no targets. A cardio activity is left out: a routine has
    /// no cardio.
    /// </summary>
    /// <returns>The exercise and the targets of each activity, in order.</returns>
    internal IEnumerable<(ExerciseSnapshot Exercise, IReadOnlyList<SetMeasurement> Targets)> RecordedSetsAsTargets()
    {
        foreach (SessionActivity activity in _activities)
        {
            if (activity.Exercise is { } exercise)
            {
                yield return (exercise, activity.WorkingSetTargets());
            }
        }
    }

    /// <summary>Records a working set in an active session, or in a correction of a completed session.</summary>
    /// <param name="activityId">The activity of the set.</param>
    /// <param name="set">The set.</param>
    /// <returns>The result of the change.</returns>
    public SessionChange RecordSet(Guid activityId, WorkingSet set)
    {
        ArgumentNullException.ThrowIfNull(set);
        if (!AcceptsSetChanges)
        {
            return SessionChange.InvalidState;
        }

        if (_activities.Exists(candidate => candidate.Sets.Any(existing => existing.Id == set.Id)))
        {
            return SessionChange.DuplicateIdentifier;
        }

        SessionActivity? activity = _activities.Find(candidate => candidate.Id == activityId);
        if (activity is null)
        {
            return SessionChange.UnknownActivity;
        }

        if (set.Measurement.Form != activity.Form)
        {
            return SessionChange.FormMismatch;
        }

        activity.Add(set);
        return SessionChange.Applied;
    }

    /// <summary>Starts a cardio activity in an active session. A cardio activity starts once.</summary>
    /// <param name="activityId">The cardio activity.</param>
    /// <param name="at">The start instant.</param>
    /// <returns>The result of the change.</returns>
    public SessionChange StartCardio(Guid activityId, DateTimeOffset at)
    {
        if (State != WorkoutSessionState.Active)
        {
            return SessionChange.InvalidState;
        }

        if (!TryFindCardio(activityId, out SessionActivity? activity, out SessionChange failure))
        {
            return failure;
        }

        if (activity.CardioPeriod is not null)
        {
            return SessionChange.InvalidActivityState;
        }

        activity.ReplaceCardioPeriod(new ActivePeriod(at, End: null));
        return SessionChange.Applied;
    }

    /// <summary>Stops a running cardio activity in an active or paused session.</summary>
    /// <param name="activityId">The cardio activity.</param>
    /// <param name="at">The stop instant. It is not before the start.</param>
    /// <returns>The result of the change.</returns>
    public SessionChange StopCardio(Guid activityId, DateTimeOffset at)
    {
        if (!IsOpen)
        {
            return SessionChange.InvalidState;
        }

        if (!TryFindCardio(activityId, out SessionActivity? activity, out SessionChange failure))
        {
            return failure;
        }

        if (activity.CardioPeriod is not { End: null } period || at < period.Start)
        {
            return SessionChange.InvalidActivityState;
        }

        activity.ReplaceCardioPeriod(period with { End = at });
        return SessionChange.Applied;
    }

    /// <summary>Gets the time from the start of a cardio activity to its stop, or to the given instant while it runs.</summary>
    /// <param name="activityId">The cardio activity.</param>
    /// <param name="at">The instant now.</param>
    /// <returns>The elapsed time, never negative, or null when the activity is not a cardio activity that started.</returns>
    public TimeSpan? GetCardioElapsed(Guid activityId, DateTimeOffset at)
    {
        return FindCardioPeriod(activityId) is { } period ? ActiveTime.Positive((period.End ?? at) - period.Start) : null;
    }

    /// <summary>
    /// Gets the active time of a cardio activity: the part of its period in which the session was active. Paused time is
    /// not active time.
    /// </summary>
    /// <param name="activityId">The cardio activity.</param>
    /// <param name="at">The instant now.</param>
    /// <returns>The active time, never negative, or null when the activity is not a cardio activity that started.</returns>
    public TimeSpan? GetCardioActiveDuration(Guid activityId, DateTimeOffset at)
    {
        return FindCardioPeriod(activityId) is { } period ? ActiveTime.Between(_activePeriods, period.Start, period.End ?? at, at) : null;
    }

    /// <summary>
    /// Starts the rest after a set of a strength activity in an active session. The new rest replaces the rest before.
    /// </summary>
    /// <param name="activityId">The strength activity of the set.</param>
    /// <param name="at">The start instant.</param>
    /// <param name="duration">The duration: whole seconds from zero to one day.</param>
    /// <returns>The result of the change.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The duration is not whole seconds from zero to one day.</exception>
    public SessionChange StartRest(Guid activityId, DateTimeOffset at, TimeSpan duration)
    {
        RestTimer.RequireValid(duration, nameof(duration));
        if (State != WorkoutSessionState.Active)
        {
            return SessionChange.InvalidState;
        }

        SessionActivity? activity = _activities.Find(candidate => candidate.Id == activityId);
        if (activity is null)
        {
            return SessionChange.UnknownActivity;
        }

        if (activity.IsCardio)
        {
            return SessionChange.FormMismatch;
        }

        Rest = new RestTimer(activityId, at, duration);
        return SessionChange.Applied;
    }

    /// <summary>Adds time to the current rest, or takes time away. The duration stays from zero to one day.</summary>
    /// <param name="change">The change in whole seconds. A negative change takes time away.</param>
    /// <returns>The result of the change.</returns>
    /// <exception cref="ArgumentException">The change is not whole seconds.</exception>
    public SessionChange AdjustRest(TimeSpan change)
    {
        RestTimer.RequireWholeSeconds(change, nameof(change));

        if (!IsOpen)
        {
            return SessionChange.InvalidState;
        }

        if (Rest is null)
        {
            return SessionChange.NoRest;
        }

        Rest = Rest with { Duration = TimeSpan.FromTicks(Math.Clamp((Rest.Duration + change).Ticks, 0, RestTimer.Maximum.Ticks)) };
        return SessionChange.Applied;
    }

    /// <summary>Ends the current rest before it finishes.</summary>
    /// <returns>The result of the change.</returns>
    public SessionChange SkipRest()
    {
        if (!IsOpen)
        {
            return SessionChange.InvalidState;
        }

        if (Rest is null)
        {
            return SessionChange.NoRest;
        }

        Rest = null;
        return SessionChange.Applied;
    }

    /// <summary>
    /// Gets the remaining rest time: the duration minus the active session time since the start. A pause freezes it. It is
    /// never negative and never more than the duration.
    /// </summary>
    /// <param name="at">The instant now.</param>
    /// <returns>The remaining time, or null when the session has no rest.</returns>
    public TimeSpan? GetRestRemaining(DateTimeOffset at)
    {
        return Rest is { } rest ? ActiveTime.Positive(rest.Duration - ActiveTime.Between(_activePeriods, rest.StartedAt, at, at)) : null;
    }

    /// <summary>
    /// Gets the activity of the most recent set, or of the cardio block that started last. It is null when nothing is
    /// logged. When two activities share the instant, the later one in the order of the workout wins.
    /// </summary>
    public Guid? MostRecentActivityId => _activities
        .Where(static activity => activity.LastLoggedAt is not null)
        .OrderBy(static activity => activity.LastLoggedAt)
        .LastOrDefault()?.Id;

    /// <summary>Gets the active time up to an instant. Paused time is not active time.</summary>
    /// <param name="at">The UTC instant that ends a period that continues.</param>
    /// <returns>The sum of the active periods.</returns>
    public TimeSpan GetActiveDuration(DateTimeOffset at)
    {
        TimeSpan total = TimeSpan.Zero;
        foreach (ActivePeriod period in _activePeriods)
        {
            total += (period.End ?? at) - period.Start;
        }

        return total;
    }

    /// <summary>Gets the paused time: the time from the start to the end, or to an instant, that is not active time.</summary>
    /// <param name="at">The instant now, for a session that did not end.</param>
    /// <returns>The paused time, never negative. A draft has none.</returns>
    public TimeSpan GetPausedDuration(DateTimeOffset at)
    {
        return StartedAt is { } start ? ActiveTime.Positive((EndedAt ?? at) - start - GetActiveDuration(at)) : TimeSpan.Zero;
    }

    private static bool IsValid(SessionMetadata metadata)
    {
        bool offsetValid = metadata.UtcOffset is not { } offset
            || (offset.Ticks % TimeSpan.TicksPerMinute == 0 && offset.Duration() <= s_maximumOffset);
        return metadata.Revision >= 1 && offsetValid && !(metadata.Notes?.Length > MAX_NOTES_LENGTH);
    }

    private void Validate()
    {
        int openPeriods = _activePeriods.Count(static period => period.End is null);
        bool lastIsOpen = _activePeriods.Count > 0 && _activePeriods[^1].End is null;
        bool valid = State switch
        {
            WorkoutSessionState.Draft => _activePeriods.Count == 0,
            WorkoutSessionState.Active => openPeriods == 1 && lastIsOpen,
            WorkoutSessionState.Paused => _activePeriods.Count > 0 && openPeriods == 0,
            WorkoutSessionState.Completed or WorkoutSessionState.Discarded => openPeriods == 0,
            _ => false,
        };
        if (!valid)
        {
            throw new InvalidDataException("The stored session state does not match its active periods.");
        }

        HashSet<Guid> activityIds = [];
        HashSet<Guid> setIds = [];
        bool unique = _activities.TrueForAll(activity =>
            activityIds.Add(activity.Id) && activity.Sets.All(set => setIds.Add(set.Id)));
        if (!unique)
        {
            throw new InvalidDataException("The stored session has an activity or set identifier more than once.");
        }

        if (_activities.Exists(static activity => activity.CardioPeriod is { End: { } end } period && end < period.Start))
        {
            throw new InvalidDataException("The stored session has a cardio activity that stops before it starts.");
        }

        if (Rest is { } rest && (!IsOpen || !_activities.Exists(activity => activity.Id == rest.ActivityId && !activity.IsCardio)))
        {
            throw new InvalidDataException("The stored rest is not in an open session or has no strength activity.");
        }
    }

    private ActivePeriod? FindCardioPeriod(Guid activityId)
    {
        return _activities.Find(candidate => candidate.Id == activityId)?.CardioPeriod;
    }

    private bool TryFindCardio(Guid activityId, [NotNullWhen(true)] out SessionActivity? activity, out SessionChange failure)
    {
        activity = _activities.Find(candidate => candidate.Id == activityId);
        failure = activity switch
        {
            null => SessionChange.UnknownActivity,
            { IsCardio: false } => SessionChange.FormMismatch,
            _ => SessionChange.Applied,
        };
        if (failure != SessionChange.Applied)
        {
            activity = null;
        }

        return activity is not null;
    }

    private void StopRunningCardio(DateTimeOffset at)
    {
        foreach (SessionActivity activity in _activities)
        {
            if (activity.CardioPeriod is { End: null } period)
            {
                activity.ReplaceCardioPeriod(period with { End = at < period.Start ? period.Start : at });
            }
        }
    }

    private bool TryFindSet(Guid setId, [NotNullWhen(true)] out SessionActivity? activity, out int index)
    {
        foreach (SessionActivity candidate in _activities)
        {
            int found = candidate.IndexOf(setId);
            if (found >= 0)
            {
                activity = candidate;
                index = found;
                return true;
            }
        }

        activity = null;
        index = -1;
        return false;
    }

    private SessionChange Move(WorkoutSessionState from, WorkoutSessionState to, DateTimeOffset at)
    {
        if (State != from)
        {
            return SessionChange.InvalidState;
        }

        if (to == WorkoutSessionState.Active)
        {
            _activePeriods.Add(new ActivePeriod(at, End: null));
        }
        else
        {
            CloseActivePeriod(at);
        }

        State = to;
        return SessionChange.Applied;
    }

    private SessionChange Finish(WorkoutSessionState to, DateTimeOffset at)
    {
        if (State == WorkoutSessionState.Active)
        {
            CloseActivePeriod(at);
        }

        StopRunningCardio(at);
        Rest = null;

        State = to;
        return SessionChange.Applied;
    }

    private void CloseActivePeriod(DateTimeOffset at)
    {
        int last = _activePeriods.Count - 1;
        _activePeriods[last] = _activePeriods[last] with { End = at };
    }
}

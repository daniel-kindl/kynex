using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Kynex.Core.Training;

/// <summary>
/// A strength exercise or a cardio block in a workout session. A strength activity has an exercise snapshot and its
/// sets in the order of completion. An activity from a routine or a repeat also has targets: the proposed starting
/// values of its sets. A cardio activity has a cardio entry, and no exercise, sets or targets.
/// </summary>
public sealed class SessionActivity
{
    private readonly List<WorkingSet> _sets;

    /// <summary>Creates an activity without targets.</summary>
    /// <param name="id">The stable identifier of the activity.</param>
    /// <param name="exercise">The snapshot of the exercise when the user added it.</param>
    /// <param name="sets">The recorded sets, in order.</param>
    public SessionActivity(Guid id, ExerciseSnapshot exercise, IEnumerable<WorkingSet> sets)
        : this(id, exercise, sets, [])
    {
    }

    /// <summary>Creates an activity.</summary>
    /// <param name="id">The stable identifier of the activity.</param>
    /// <param name="exercise">The snapshot of the exercise when the user added it.</param>
    /// <param name="sets">The recorded sets, in order.</param>
    /// <param name="targets">The targets, in order, in the measurement form of the exercise.</param>
    /// <exception cref="ArgumentException">A target is in another measurement form.</exception>
    public SessionActivity(Guid id, ExerciseSnapshot exercise, IEnumerable<WorkingSet> sets, IEnumerable<SetMeasurement> targets)
        : this(id, exercise, sets, targets, routineRest: null)
    {
    }

    /// <summary>Creates an activity with the rest override of its routine activity.</summary>
    /// <param name="id">The stable identifier of the activity.</param>
    /// <param name="exercise">The snapshot of the exercise when the user added it.</param>
    /// <param name="sets">The recorded sets, in order.</param>
    /// <param name="targets">The targets, in order, in the measurement form of the exercise.</param>
    /// <param name="routineRest">The rest override of the routine activity, or null when it has none.</param>
    /// <exception cref="ArgumentException">A target is in another measurement form.</exception>
    public SessionActivity(Guid id, ExerciseSnapshot exercise, IEnumerable<WorkingSet> sets, IEnumerable<SetMeasurement> targets, TimeSpan? routineRest)
    {
        RoutineRest = routineRest;
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(sets);
        ArgumentNullException.ThrowIfNull(targets);
        Id = id;
        Exercise = exercise;
        _sets = [.. sets];
        Targets = [.. targets];
        if (!SetMeasurement.AllHaveForm(Targets, exercise.Form))
        {
            throw new ArgumentException("A target is not in the measurement form of the exercise.", nameof(targets));
        }
    }

    /// <summary>Creates a cardio activity that has not started.</summary>
    /// <param name="id">The stable identifier of the activity.</param>
    /// <param name="cardio">The cardio values.</param>
    public SessionActivity(Guid id, CardioEntry cardio)
        : this(id, cardio, period: null)
    {
    }

    /// <summary>Creates a cardio activity.</summary>
    /// <param name="id">The stable identifier of the activity.</param>
    /// <param name="cardio">The cardio values.</param>
    /// <param name="period">The start and the stop of the cardio activity, or null when it has not started.</param>
    public SessionActivity(Guid id, CardioEntry cardio, ActivePeriod? period)
    {
        ArgumentNullException.ThrowIfNull(cardio);
        Id = id;
        Cardio = cardio;
        CardioPeriod = period;
        _sets = [];
        Targets = [];
    }

    /// <summary>Gets the stable identifier of the activity.</summary>
    public Guid Id { get; }

    /// <summary>Gets the snapshot of the exercise when the user added it, or null for a cardio activity.</summary>
    public ExerciseSnapshot? Exercise { get; }

    /// <summary>Gets the cardio values, or null for a strength activity.</summary>
    public CardioEntry? Cardio { get; private set; }

    /// <summary>
    /// Gets the start and the stop of a cardio activity. It is null for a strength activity and for a cardio activity that
    /// has not started. The end is null while the cardio activity runs.
    /// </summary>
    public ActivePeriod? CardioPeriod { get; private set; }

    /// <summary>
    /// Gets the rest override that the activity copied from its routine activity, or null. It comes first when Kynex picks
    /// the rest after a set.
    /// </summary>
    public TimeSpan? RoutineRest { get; }

    /// <summary>Gets a value indicating whether the activity is a cardio block.</summary>
    [MemberNotNullWhen(true, nameof(Cardio))]
    [MemberNotNullWhen(false, nameof(Exercise), nameof(ExerciseName), nameof(Form))]
    public bool IsCardio => Cardio is not null;

    /// <summary>Gets the name of the exercise, as the user saw it, or null for a cardio activity.</summary>
    public string? ExerciseName => Exercise?.Name;

    /// <summary>Gets the measurement form of each set of the activity, or null for a cardio activity.</summary>
    public MeasurementForm? Form => Exercise?.Form;

    /// <summary>Gets the recorded sets, in order.</summary>
    public IReadOnlyList<WorkingSet> Sets => _sets;

    internal void RecordInitialRest(TimeSpan duration)
    {
        _sets[^1] = _sets[^1] with { InitialRest = duration };
    }

    /// <summary>Gets the targets, in order. A target does not change when the user records a set with other values.</summary>
    public IReadOnlyList<SetMeasurement> Targets { get; }

    /// <summary>
    /// Gets the time of the latest recorded set, or the start of the cardio block, or null when the activity has neither.
    /// </summary>
    public DateTimeOffset? LastLoggedAt => IsCardio ? CardioPeriod?.Start : LastSetAt();

    /// <summary>
    /// Gives the values of the recorded working sets as targets, in order, for a repeat or a new routine. A warm-up set is
    /// left out: a target has no warm-up mark, so a copied warm-up would become a working target (AC-008).
    /// </summary>
    /// <returns>The values of each set that is not a warm-up set.</returns>
    internal IReadOnlyList<SetMeasurement> WorkingSetTargets()
    {
        return _sets.FindAll(static set => !set.IsWarmup).ConvertAll(static set => set.Measurement);
    }

    internal void Add(WorkingSet set)
    {
        _sets.Add(set);
    }

    internal void Replace(int index, WorkingSet set)
    {
        _sets[index] = set;
    }

    internal int IndexOf(Guid setId)
    {
        return _sets.FindIndex(set => set.Id == setId);
    }

    internal void RemoveAt(int index)
    {
        _sets.RemoveAt(index);
    }

    internal void ReplaceCardio(CardioEntry cardio)
    {
        Cardio = cardio;
    }

    internal void ReplaceCardioPeriod(ActivePeriod period)
    {
        CardioPeriod = period;
    }

    /// <summary>Moves the set times and the cardio period by a time, and keeps them between the start and the end.</summary>
    /// <param name="move">The time to add.</param>
    /// <param name="start">The earliest time.</param>
    /// <param name="end">The latest time.</param>
    internal void MoveTimes(TimeSpan move, DateTimeOffset start, DateTimeOffset end)
    {
        for (int index = 0; index < _sets.Count; index++)
        {
            _sets[index] = _sets[index] with { CompletedAt = Clamp(_sets[index].CompletedAt + move, start, end) };
        }

        if (CardioPeriod is { } period)
        {
            CardioPeriod = new ActivePeriod(Clamp(period.Start + move, start, end), period.End is { } stop ? Clamp(stop + move, start, end) : null);
        }
    }

    private static DateTimeOffset Clamp(DateTimeOffset value, DateTimeOffset start, DateTimeOffset end)
    {
        DateTimeOffset notBefore = value < start ? start : value;
        return notBefore > end ? end : notBefore;
    }

    private DateTimeOffset? LastSetAt()
    {
        return _sets.Count == 0 ? null : System.Linq.Enumerable.Max(_sets, static set => set.CompletedAt);
    }
}

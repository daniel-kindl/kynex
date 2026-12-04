using System;
using System.Collections.Generic;

namespace Kynex.Core.Training;

/// <summary>
/// A strength exercise in a workout session, with its sets in the order of completion. An activity from a routine
/// or a repeat also has targets: the proposed starting values of its sets.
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
    {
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

    /// <summary>Gets the stable identifier of the activity.</summary>
    public Guid Id { get; }

    /// <summary>Gets the snapshot of the exercise when the user added it.</summary>
    public ExerciseSnapshot Exercise { get; }

    /// <summary>Gets the name of the exercise, as the user saw it.</summary>
    public string ExerciseName => Exercise.Name;

    /// <summary>Gets the measurement form of each set of the activity.</summary>
    public MeasurementForm Form => Exercise.Form;

    /// <summary>Gets the recorded sets, in order.</summary>
    public IReadOnlyList<WorkingSet> Sets => _sets;

    /// <summary>Gets the targets, in order. A target does not change when the user records a set with other values.</summary>
    public IReadOnlyList<SetMeasurement> Targets { get; }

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
}

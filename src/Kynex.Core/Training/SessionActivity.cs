using System;
using System.Collections.Generic;

namespace Kynex.Core.Training;

/// <summary>A strength exercise in a workout session, with its sets in the order of completion.</summary>
public sealed class SessionActivity
{
    private readonly List<WorkingSet> _sets;

    /// <summary>Creates an activity.</summary>
    /// <param name="id">The stable identifier of the activity.</param>
    /// <param name="exercise">The snapshot of the exercise when the user added it.</param>
    /// <param name="sets">The recorded sets, in order.</param>
    public SessionActivity(Guid id, ExerciseSnapshot exercise, IEnumerable<WorkingSet> sets)
    {
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(sets);
        Id = id;
        Exercise = exercise;
        _sets = [.. sets];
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

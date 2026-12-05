using System;
using System.Collections.Generic;

namespace Kynex.Core.Training;

/// <summary>
/// An exercise in a routine, with its targets. A target is a proposed set: the starting values that a workout
/// from the routine offers to the user.
/// </summary>
public sealed class RoutineActivity
{
    private List<SetMeasurement> _targets;

    /// <summary>Creates a routine activity.</summary>
    /// <param name="id">The stable identifier of the activity.</param>
    /// <param name="exercise">The snapshot of the exercise.</param>
    /// <param name="targets">The targets, in order, in the measurement form of the exercise.</param>
    /// <exception cref="ArgumentException">A target is in another measurement form.</exception>
    public RoutineActivity(Guid id, ExerciseSnapshot exercise, IEnumerable<SetMeasurement> targets)
        : this(id, exercise, targets, rest: null)
    {
    }

    /// <summary>Creates a routine activity with a rest override.</summary>
    /// <param name="id">The stable identifier of the activity.</param>
    /// <param name="exercise">The snapshot of the exercise.</param>
    /// <param name="targets">The targets, in order, in the measurement form of the exercise.</param>
    /// <param name="rest">The rest after each set of this activity, or null for the default.</param>
    /// <exception cref="ArgumentException">A target is in another measurement form.</exception>
    public RoutineActivity(Guid id, ExerciseSnapshot exercise, IEnumerable<SetMeasurement> targets, TimeSpan? rest)
    {
        Rest = rest;
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(targets);
        Id = id;
        Exercise = exercise;
        _targets = [.. targets];
        if (!SetMeasurement.AllHaveForm(_targets, exercise.Form))
        {
            throw new ArgumentException("A target is not in the measurement form of the exercise.", nameof(targets));
        }
    }

    /// <summary>Gets the stable identifier of the activity.</summary>
    public Guid Id { get; }

    /// <summary>Gets the snapshot of the exercise.</summary>
    public ExerciseSnapshot Exercise { get; }

    /// <summary>Gets the measurement form of each target.</summary>
    public MeasurementForm Form => Exercise.Form;

    /// <summary>Gets the targets, in order.</summary>
    public IReadOnlyList<SetMeasurement> Targets => _targets;

    /// <summary>Gets the rest after each set of this activity, or null when the exercise or global default applies.</summary>
    public TimeSpan? Rest { get; private set; }

    internal void ReplaceRest(TimeSpan? rest)
    {
        Rest = rest;
    }

    internal void ReplaceTargets(IEnumerable<SetMeasurement> targets)
    {
        _targets = [.. targets];
    }
}

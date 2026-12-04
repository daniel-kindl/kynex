using System;
using System.Collections.Generic;
using System.Linq;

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
    {
        ArgumentNullException.ThrowIfNull(exercise);
        ArgumentNullException.ThrowIfNull(targets);
        Id = id;
        Exercise = exercise;
        _targets = [.. targets];
        if (!HasForm(_targets, exercise.Form))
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

    internal static bool HasForm(IEnumerable<SetMeasurement> targets, MeasurementForm form)
    {
        return targets.All(target => target.Form == form);
    }

    internal void ReplaceTargets(IEnumerable<SetMeasurement> targets)
    {
        _targets = [.. targets];
    }
}

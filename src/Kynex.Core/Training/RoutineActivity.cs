using System;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Kynex.Core.Training;

/// <summary>
/// A strength exercise or a cardio block in a routine. A strength activity has its targets: a target is a proposed set,
/// the starting values that a workout from the routine offers to the user. A cardio activity has only its cardio type,
/// and no exercise, targets or rest. It shares the activity order with the strength activities.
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

    /// <summary>Creates a cardio activity.</summary>
    /// <param name="id">The stable identifier of the activity.</param>
    /// <param name="cardioType">The kind of cardio.</param>
    /// <exception cref="ArgumentOutOfRangeException">The cardio type is not defined.</exception>
    public RoutineActivity(Guid id, CardioType cardioType)
    {
        if (!Enum.IsDefined(cardioType))
        {
            throw new ArgumentOutOfRangeException(nameof(cardioType), cardioType, "The cardio type is not defined.");
        }

        Id = id;
        CardioType = cardioType;
        _targets = [];
    }

    /// <summary>Gets the stable identifier of the activity.</summary>
    public Guid Id { get; }

    /// <summary>Gets the snapshot of the exercise, or null for a cardio activity.</summary>
    public ExerciseSnapshot? Exercise { get; }

    /// <summary>Gets the kind of cardio, or null for a strength activity.</summary>
    public CardioType? CardioType { get; }

    /// <summary>Gets a value indicating whether the activity is a cardio block.</summary>
    [MemberNotNullWhen(true, nameof(CardioType))]
    [MemberNotNullWhen(false, nameof(Exercise), nameof(Form))]
    public bool IsCardio => CardioType is not null;

    /// <summary>Gets the measurement form of each target, or null for a cardio activity.</summary>
    public MeasurementForm? Form => Exercise?.Form;

    /// <summary>Gets the targets, in order. A cardio activity has none.</summary>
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

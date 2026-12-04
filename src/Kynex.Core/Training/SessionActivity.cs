using System;
using System.Collections.Generic;

namespace Kynex.Core.Training;

/// <summary>A strength exercise in a workout session, with its sets in the order of completion.</summary>
public sealed class SessionActivity
{
    private readonly List<WorkingSet> _sets;

    /// <summary>Creates an activity.</summary>
    /// <param name="id">The stable identifier of the activity.</param>
    /// <param name="exerciseName">The name of the exercise.</param>
    /// <param name="form">The measurement form of each set of the activity.</param>
    /// <param name="sets">The recorded sets, in order.</param>
    public SessionActivity(Guid id, string exerciseName, MeasurementForm form, IEnumerable<WorkingSet> sets)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(exerciseName);
        ArgumentNullException.ThrowIfNull(sets);
        if (!Enum.IsDefined(form))
        {
            throw new ArgumentOutOfRangeException(nameof(form), form, "The measurement form is not defined.");
        }

        Id = id;
        ExerciseName = exerciseName;
        Form = form;
        _sets = [.. sets];
    }

    /// <summary>Gets the stable identifier of the activity.</summary>
    public Guid Id { get; }

    /// <summary>Gets the name of the exercise.</summary>
    public string ExerciseName { get; }

    /// <summary>Gets the measurement form of each set of the activity.</summary>
    public MeasurementForm Form { get; }

    /// <summary>Gets the recorded sets, in order.</summary>
    public IReadOnlyList<WorkingSet> Sets => _sets;

    internal void Add(WorkingSet set)
    {
        _sets.Add(set);
    }
}

using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Training;

/// <summary>Starts, ends and reads the timed sets of a workout (R24) and the end mode of each exercise.</summary>
public sealed class TimedSetCommands
{
    private const string BEGIN = "begin-timed-set";
    private const string END = "end-timed-set";
    private const string READ_MARKER = "read-timed-set-marker";
    private const string READ_OVERTIME = "read-exercise-overtime";
    private const string SET_OVERTIME = "set-exercise-overtime";

    private readonly IWorkoutSessionRepository _repository;

    /// <summary>Initializes a new instance of the <see cref="TimedSetCommands"/> class.</summary>
    /// <param name="repository">The store.</param>
    public TimedSetCommands(IWorkoutSessionRepository repository)
    {
        ArgumentNullException.ThrowIfNull(repository);
        _repository = repository;
    }

    /// <summary>
    /// Writes the marker of a timed set and reads the lead-in and the end mode in the same transaction. The timer starts only
    /// after the marker is durable.
    /// </summary>
    /// <param name="marker">The marker: the session, the activity and the number of the set.</param>
    /// <param name="exerciseId">The exercise of the activity, or null when it has no identifier.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The lead-in and the end mode.</returns>
    /// <exception cref="ArgumentNullException">The marker is null.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The set number is below one.</exception>
    /// <exception cref="WorkoutStoreException">The store could not write.</exception>
    public Task<TimedSetStart> BeginAsync(TimedSetMarker marker, Guid? exerciseId, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(marker);
        ArgumentOutOfRangeException.ThrowIfLessThan(marker.SetNumber, 1, nameof(marker));
        return _repository.UpdateAsync(
            BEGIN,
            unit =>
            {
                unit.SaveTimedSetMarker(marker);
                return new TimedSetStart(
                    unit.FindLeadIn() ?? TrainingSettingsCommands.ShippedLeadIn,
                    exerciseId is { } id && unit.FindExerciseOvertime(id));
            },
            cancellationToken);
    }

    /// <summary>Removes the marker of a session: the timed set was stopped, cancelled or dismissed.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>A task that completes when the store committed the change.</returns>
    /// <exception cref="WorkoutStoreException">The store could not write.</exception>
    public Task EndAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return _repository.UpdateAsync(
            END,
            unit =>
            {
                unit.DeleteTimedSetMarker(sessionId);
                return true;
            },
            cancellationToken);
    }

    /// <summary>Reads the marker of a session.</summary>
    /// <param name="sessionId">The session.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The marker, or null when the session has none.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<TimedSetMarker?> FindMarkerAsync(Guid sessionId, CancellationToken cancellationToken)
    {
        return _repository.ReadAsync(READ_MARKER, unit => unit.FindTimedSetMarker(sessionId), cancellationToken);
    }

    /// <summary>Reads whether an exercise counts on past the target of a timed set.</summary>
    /// <param name="exerciseId">The exercise.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>True when the exercise counts on.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<bool> GetOvertimeAsync(Guid exerciseId, CancellationToken cancellationToken)
    {
        return _repository.ReadAsync(READ_OVERTIME, unit => unit.FindExerciseOvertime(exerciseId), cancellationToken);
    }

    /// <summary>Sets whether an exercise counts on past the target of a timed set.</summary>
    /// <param name="exerciseId">The built-in or custom exercise.</param>
    /// <param name="countsOn">True to count on.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>True when the store applied the flag. False when the exercise does not exist.</returns>
    /// <exception cref="WorkoutStoreException">The store could not write.</exception>
    public Task<bool> SetOvertimeAsync(Guid exerciseId, bool countsOn, CancellationToken cancellationToken)
    {
        return _repository.UpdateAsync(
            SET_OVERTIME,
            unit =>
            {
                if (BuiltInExercises.Find(exerciseId) is null && unit.FindCustomExercise(exerciseId) is null)
                {
                    return false;
                }

                unit.SaveExerciseOvertime(exerciseId, countsOn);
                return true;
            },
            cancellationToken);
    }
}

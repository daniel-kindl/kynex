using System;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.Training;

/// <summary>
/// The commands that read and change the exercise catalog. A command reports
/// <see cref="CatalogCommandOutcome.Applied"/> only after the store committed the change.
/// </summary>
public sealed class ExerciseCatalogCommands
{
    private const string CREATE_EXERCISE = "create-exercise";
    private const string ARCHIVE_EXERCISE = "archive-exercise";
    private const string FIND_EXERCISE = "find-exercise";

    private readonly IWorkoutSessionRepository _repository;

    /// <summary>Creates the commands.</summary>
    /// <param name="repository">The store of workout sessions and custom exercises.</param>
    public ExerciseCatalogCommands(IWorkoutSessionRepository repository)
    {
        ArgumentNullException.ThrowIfNull(repository);
        _repository = repository;
    }

    /// <summary>Creates a custom exercise.</summary>
    /// <param name="exerciseId">The stable identifier of the new exercise.</param>
    /// <param name="name">The name of the exercise.</param>
    /// <param name="form">The measurement form of each set of the exercise.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentException">The name is empty.</exception>
    /// <exception cref="ArgumentOutOfRangeException">The form is not defined.</exception>
    public Task<CatalogCommandResult> CreateCustomAsync(Guid exerciseId, string name, MeasurementForm form, CancellationToken cancellationToken)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(name);
        ThrowIfUndefined(form);
        return RunAsync(
            CREATE_EXERCISE,
            unit =>
            {
                if (BuiltInExercises.Find(exerciseId) is not null || unit.FindCustomExercise(exerciseId) is not null)
                {
                    return new CatalogCommandResult(CatalogCommandOutcome.DuplicateIdentifier, Exercise: null);
                }

                ExerciseDefinition exercise = new(exerciseId, name, form, BuiltInKey: null, IsArchived: false);
                unit.SaveCustomExercise(exercise);
                return new CatalogCommandResult(CatalogCommandOutcome.Applied, exercise);
            },
            cancellationToken);
    }

    /// <summary>
    /// Archives a custom exercise. Kynex keeps an archived exercise for history and backup, but does not offer it
    /// for new activities. A built-in exercise cannot be archived.
    /// </summary>
    /// <param name="exerciseId">The exercise identifier.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<CatalogCommandResult> ArchiveAsync(Guid exerciseId, CancellationToken cancellationToken)
    {
        return RunAsync(
            ARCHIVE_EXERCISE,
            unit =>
            {
                if (BuiltInExercises.Find(exerciseId) is { } builtIn)
                {
                    return new CatalogCommandResult(CatalogCommandOutcome.ReadOnly, builtIn);
                }

                if (unit.FindCustomExercise(exerciseId) is not { } exercise)
                {
                    return new CatalogCommandResult(CatalogCommandOutcome.NotFound, Exercise: null);
                }

                ExerciseDefinition archived = exercise with { IsArchived = true };
                unit.SaveCustomExercise(archived);
                return new CatalogCommandResult(CatalogCommandOutcome.Applied, archived);
            },
            cancellationToken);
    }

    /// <summary>Reads a built-in or custom exercise.</summary>
    /// <param name="exerciseId">The exercise identifier.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The exercise, or null when the catalog has no such exercise.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<ExerciseDefinition?> FindAsync(Guid exerciseId, CancellationToken cancellationToken)
    {
        return BuiltInExercises.Find(exerciseId) is { } builtIn
            ? Task.FromResult<ExerciseDefinition?>(builtIn)
            : _repository.UpdateAsync(FIND_EXERCISE, unit => unit.FindCustomExercise(exerciseId), cancellationToken);
    }

    /// <summary>Rejects a measurement form that the enumeration does not define.</summary>
    /// <param name="form">The measurement form.</param>
    /// <exception cref="ArgumentOutOfRangeException">The form is not defined.</exception>
    private static void ThrowIfUndefined(MeasurementForm form)
    {
        if (!Enum.IsDefined(form))
        {
            throw new ArgumentOutOfRangeException(nameof(form), form, "The measurement form is not defined.");
        }
    }

    private async Task<CatalogCommandResult> RunAsync(
        string operation,
        Func<IWorkoutSessionUnit, CatalogCommandResult> work,
        CancellationToken cancellationToken)
    {
        try
        {
            return await _repository.UpdateAsync(operation, work, cancellationToken).ConfigureAwait(false);
        }
        catch (WorkoutStoreException)
        {
            return new CatalogCommandResult(CatalogCommandOutcome.StoreFailed, Exercise: null);
        }
    }
}

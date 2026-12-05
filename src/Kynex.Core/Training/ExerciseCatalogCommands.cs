using System;
using System.Collections.Generic;
using System.Linq;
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
    private const string SET_FAVORITE = "set-favorite";
    private const string SET_EXERCISE_REST = "set-exercise-rest";
    private const string READ_FAVORITES = "read-favorites";
    private const string READ_RECENT = "read-recent";
    private const string SEARCH_EXERCISES = "search-exercises";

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

    /// <summary>Marks or unmarks a built-in or custom exercise as a favorite.</summary>
    /// <param name="exerciseId">The exercise identifier.</param>
    /// <param name="isFavorite">True to mark the exercise, false to unmark it.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    public Task<CatalogCommandResult> SetFavoriteAsync(Guid exerciseId, bool isFavorite, CancellationToken cancellationToken)
    {
        return RunAsync(
            SET_FAVORITE,
            unit =>
            {
                ExerciseDefinition? exercise = BuiltInExercises.Find(exerciseId) ?? unit.FindCustomExercise(exerciseId);
                if (exercise is null)
                {
                    return new CatalogCommandResult(CatalogCommandOutcome.NotFound, Exercise: null);
                }

                unit.SetFavorite(exerciseId, isFavorite);
                return new CatalogCommandResult(CatalogCommandOutcome.Applied, exercise);
            },
            cancellationToken);
    }

    /// <summary>
    /// Sets the rest after each set of a built-in or custom exercise. It comes after a routine activity override and before
    /// the global default.
    /// </summary>
    /// <param name="exerciseId">The exercise identifier.</param>
    /// <param name="rest">The rest, or null to use the global default.</param>
    /// <param name="cancellationToken">Cancels the command before it starts.</param>
    /// <returns>The result.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The rest is not whole seconds from zero to one day.</exception>
    public Task<CatalogCommandResult> SetRestAsync(Guid exerciseId, TimeSpan? rest, CancellationToken cancellationToken)
    {
        if (rest is { } value)
        {
            RestTimer.RequireValid(value, nameof(rest));
        }

        return RunAsync(
            SET_EXERCISE_REST,
            unit =>
            {
                ExerciseDefinition? exercise = BuiltInExercises.Find(exerciseId) ?? unit.FindCustomExercise(exerciseId);
                if (exercise is null)
                {
                    return new CatalogCommandResult(CatalogCommandOutcome.NotFound, Exercise: null);
                }

                unit.SaveExerciseRest(exerciseId, rest);
                return new CatalogCommandResult(CatalogCommandOutcome.Applied, exercise);
            },
            cancellationToken);
    }

    /// <summary>Reads the favorite exercises that are not archived, in name order.</summary>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The favorite exercises.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<IReadOnlyList<ExerciseDefinition>> FavoritesAsync(CancellationToken cancellationToken)
    {
        return _repository.UpdateAsync(
            READ_FAVORITES,
            unit =>
            {
                IReadOnlySet<Guid> favorites = unit.ReadFavoriteExerciseIds();
                return InNameOrder(Active(unit).Where(exercise => favorites.Contains(exercise.Id)));
            },
            cancellationToken);
    }

    /// <summary>
    /// Reads the exercises that the user recorded most recently, without duplicates. The list has no archived
    /// exercise and no exercise of a discarded session.
    /// </summary>
    /// <param name="count">The largest number of exercises to return.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The recent exercises, newest first.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The count is zero or negative.</exception>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<IReadOnlyList<ExerciseDefinition>> RecentAsync(int count, CancellationToken cancellationToken)
    {
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(count);
        return _repository.UpdateAsync<IReadOnlyList<ExerciseDefinition>>(
            READ_RECENT,
            unit =>
            {
                Dictionary<Guid, ExerciseDefinition> active = Active(unit).ToDictionary(static exercise => exercise.Id);
                return [.. unit.ReadRecentExerciseIds()
                    .Select(active.GetValueOrDefault)
                    .OfType<ExerciseDefinition>()
                    .Take(count)];
            },
            cancellationToken);
    }

    /// <summary>
    /// Finds the exercises that are not archived and whose name contains the text, case-insensitively.
    /// The search ignores white space at the start and the end of the text. Blank text finds every exercise.
    /// </summary>
    /// <param name="text">The text to find.</param>
    /// <param name="cancellationToken">Cancels the read.</param>
    /// <returns>The exercises found, in name order.</returns>
    /// <exception cref="WorkoutStoreException">The store could not read.</exception>
    public Task<IReadOnlyList<ExerciseDefinition>> SearchAsync(string text, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(text);
        string query = text.Trim();
        return _repository.UpdateAsync(
            SEARCH_EXERCISES,
            unit => InNameOrder(Active(unit).Where(exercise => exercise.Name.Contains(query, StringComparison.OrdinalIgnoreCase))),
            cancellationToken);
    }

    /// <summary>Gets the built-in exercises and the custom exercises that are not archived.</summary>
    /// <param name="unit">The store transaction.</param>
    /// <returns>The active exercises.</returns>
    private static IEnumerable<ExerciseDefinition> Active(IExerciseCatalogUnit unit)
    {
        return BuiltInExercises.All.Concat(unit.ReadCustomExercises()).Where(static exercise => !exercise.IsArchived);
    }

    private static IReadOnlyList<ExerciseDefinition> InNameOrder(IEnumerable<ExerciseDefinition> exercises)
    {
        return [.. exercises.OrderBy(static exercise => exercise.Name, StringComparer.OrdinalIgnoreCase)];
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

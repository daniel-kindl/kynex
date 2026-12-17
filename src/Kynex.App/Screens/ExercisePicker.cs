using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Formatting;
using Kynex.App.Presentation;
using Kynex.App.Text;
using Kynex.Core.Training;

namespace Kynex.App.Screens;

/// <summary>
/// The exercise picker of the active workout: the recent exercises, the cardio kinds and a search. Only the result of
/// the latest search shows, also when an older search ends later.
/// </summary>
/// <param name="formatter">The value formatter, which matches and orders the shown names.</param>
/// <param name="search">Finds the exercises for a text.</param>
/// <param name="recent">Gives the exercises that the user recorded last.</param>
/// <param name="toChoice">Makes the choice that adds an exercise.</param>
/// <param name="cardioOptions">Makes the choices that add a cardio block.</param>
/// <param name="readFailed">Tells the screen that a read failed.</param>
/// <param name="openChanged">Tells the screen that the picker shows or hides.</param>
internal sealed class ExercisePicker(
    ValueFormatter formatter,
    Func<string, Task<IReadOnlyList<ExerciseDefinition>>> search,
    Func<Task<IReadOnlyList<ExerciseDefinition>>> recent,
    Func<ExerciseDefinition, ExerciseChoice> toChoice,
    Func<IEnumerable<ExerciseChoice>> cardioOptions,
    Action readFailed,
    Action openChanged) : ObservableObject
{
    private const int RECENT_COUNT = 5;

    private int _searchCount;

    /// <summary>Gets the command that hides the picker.</summary>
    public RelayCommand CloseCommand => field ??= new RelayCommand(() => _ = Close());

    /// <summary>Creates a picker that reads the exercise catalog of the store.</summary>
    /// <param name="context">The screen context.</param>
    /// <param name="addExercise">Adds the exercise with this identifier to the screen.</param>
    /// <param name="addCardio">Adds a cardio block of this kind to the screen.</param>
    /// <param name="readFailed">Tells the screen that a read failed.</param>
    /// <param name="openChanged">Tells the screen that the picker shows or hides.</param>
    /// <returns>The picker.</returns>
    public static ExercisePicker ForCatalog(
        ScreenContext context,
        Func<Guid, Task> addExercise,
        Func<CardioType, Task> addCardio,
        Action readFailed,
        Action openChanged)
    {
        ArgumentNullException.ThrowIfNull(context);
        ArgumentNullException.ThrowIfNull(addExercise);
        ArgumentNullException.ThrowIfNull(addCardio);
        return new ExercisePicker(
            context.Formatter,
            async text => Find(context.Formatter, await context.Services.Catalog.SearchAsync(string.Empty, ScreenContext.NoCancel).ConfigureAwait(true), text),
            () => context.Services.Catalog.RecentAsync(RECENT_COUNT, ScreenContext.NoCancel),
            exercise => ToChoice(context.Formatter, exercise, addExercise),
            () => CardioOptions(context.Formatter, addCardio),
            readFailed,
            openChanged);
    }

    /// <summary>Gets the text key of what a measurement form records.</summary>
    /// <param name="form">The measurement form.</param>
    /// <returns>The text key.</returns>
    internal static string FormKey(MeasurementForm form)
    {
        return form switch
        {
            MeasurementForm.WeightAndReps => TextKey.FORM_WEIGHT_REPS,
            MeasurementForm.Reps => TextKey.FORM_REPS,
            MeasurementForm.AssistedReps => TextKey.FORM_ASSISTED,
            MeasurementForm.Duration => TextKey.FORM_DURATION,
            MeasurementForm.WeightAndDuration => TextKey.FORM_WEIGHT_DURATION,
            MeasurementForm.Bodyweight => TextKey.FORM_BODYWEIGHT,
            _ => TextKey.VALUE_ABSENT,
        };
    }

    private static ExerciseChoice ToChoice(ValueFormatter formatter, ExerciseDefinition exercise, Func<Guid, Task> addExercise)
    {
        Guid exerciseId = exercise.Id;
        string name = formatter.ExerciseName(exercise);
        return new ExerciseChoice(
            name,
            formatter.Format(FormKey(exercise.Form)),
            formatter.Format(TextKey.ADD_ACTIVITY_NAME, name),
            new AsyncCommand(() => addExercise(exerciseId)));
    }

    private static IEnumerable<ExerciseChoice> CardioOptions(ValueFormatter formatter, Func<CardioType, Task> addCardio)
    {
        return Enum.GetValues<CardioType>().Select(type =>
        {
            string name = CardioNames.Of(formatter, type);
            return new ExerciseChoice(
                name,
                string.Empty,
                formatter.Format(TextKey.ADD_ACTIVITY_NAME, name),
                new AsyncCommand(() => addCardio(type)));
        });
    }

    /// <summary>Gets a value indicating whether the picker shows.</summary>
    public bool IsOpen
    {
        get;
        private set
        {
            if (SetProperty(ref field, value))
            {
                openChanged();
            }
        }
    }

    /// <summary>Gets or sets the search text. A change searches again.</summary>
    public string SearchText
    {
        get;
        set
        {
            if (SetProperty(ref field, value))
            {
                OnPropertyChanged(nameof(HasRecentChoices));
                OnPropertyChanged(nameof(HasCardioChoices));
                Detached.Run(SearchAsync(value));
            }
        }
    } = string.Empty;

    /// <summary>Gets the exercises that the latest search found, in name order.</summary>
    public ObservableCollection<ExerciseChoice> Results { get; } = [];

    /// <summary>Gets the exercises that the user recorded last.</summary>
    public ObservableCollection<ExerciseChoice> RecentChoices { get; } = [];

    /// <summary>Gets the cardio kinds that the user can add.</summary>
    public ObservableCollection<ExerciseChoice> CardioChoices { get; } = [];

    /// <summary>Gets a value indicating whether the picker shows recent exercises: it has some, and no search runs.</summary>
    public bool HasRecentChoices => RecentChoices.Count > 0 && string.IsNullOrWhiteSpace(SearchText);

    /// <summary>Gets a value indicating whether the picker shows the cardio kinds: no search runs.</summary>
    public bool HasCardioChoices => CardioChoices.Count > 0 && string.IsNullOrWhiteSpace(SearchText);

    /// <summary>Gets a value indicating whether a search found nothing, so the picker says so.</summary>
    public bool HasNoResults => Results.Count == 0 && !string.IsNullOrWhiteSpace(SearchText);

    /// <summary>Shows the picker with an empty search, and reads its choices.</summary>
    /// <returns>A task that completes when the choices show.</returns>
    public async Task OpenAsync()
    {
        SearchText = string.Empty;
        IsOpen = true;
        try
        {
            IReadOnlyList<ExerciseDefinition> found = await recent().ConfigureAwait(true);
            Replace(RecentChoices, found.Select(toChoice));
            OnPropertyChanged(nameof(HasRecentChoices));
        }
        catch (WorkoutStoreException)
        {
            readFailed();
        }

        Replace(CardioChoices, cardioOptions());
        OnPropertyChanged(nameof(HasCardioChoices));
        await SearchAsync(string.Empty).ConfigureAwait(true);
    }

    /// <summary>Hides the picker.</summary>
    /// <returns>True when the picker showed and now hides.</returns>
    public bool Close()
    {
        bool wasOpen = IsOpen;
        IsOpen = false;
        return wasOpen;
    }

    /// <summary>Searches the exercises. A newer search makes the result of this one obsolete.</summary>
    /// <param name="text">The text to find.</param>
    /// <returns>A task that completes when the search ends.</returns>
    public async Task SearchAsync(string text)
    {
        int number = ++_searchCount;
        try
        {
            IReadOnlyList<ExerciseDefinition> found = await search(text ?? string.Empty).ConfigureAwait(true);
            if (number == _searchCount)
            {
                Replace(Results, WithCardio(found.Select(toChoice), text ?? string.Empty));
                OnPropertyChanged(nameof(HasNoResults));
            }
        }
        catch (WorkoutStoreException)
        {
            readFailed();
        }
    }

    /// <summary>
    /// Finds the exercises whose shown name contains a text, and puts them in the order of the shown names (AC-040). The
    /// catalog command searches the stored English name, so the picker reads every exercise and filters it here.
    /// </summary>
    /// <param name="formatter">The value formatter.</param>
    /// <param name="exercises">The exercises to search.</param>
    /// <param name="text">The text to find. Blank text finds every exercise.</param>
    /// <returns>The exercises found.</returns>
    private static IReadOnlyList<ExerciseDefinition> Find(ValueFormatter formatter, IReadOnlyList<ExerciseDefinition> exercises, string text)
    {
        string query = text.Trim();
        return [.. exercises
            .Select(exercise => (Exercise: exercise, Name: formatter.ExerciseName(exercise)))
            .Where(entry => formatter.NameContains(entry.Name, query))
            .Order(Comparer<(ExerciseDefinition Exercise, string Name)>.Create((left, right) => formatter.CompareNames(left.Name, right.Name)))
            .Select(static entry => entry.Exercise)];
    }

    /// <summary>
    /// Adds the cardio kinds whose shown name contains the text, in the order of the shown names. A blank text adds none,
    /// because the picker lists the cardio kinds apart then.
    /// </summary>
    /// <param name="exercises">The exercises that the search found.</param>
    /// <param name="text">The search text.</param>
    /// <returns>The choices to show.</returns>
    private IEnumerable<ExerciseChoice> WithCardio(IEnumerable<ExerciseChoice> exercises, string text)
    {
        string query = text.Trim();
        return query.Length == 0
            ? exercises
            : exercises
                .Concat(cardioOptions().Where(choice => formatter.NameContains(choice.Name, query)))
                .Order(Comparer<ExerciseChoice>.Create((left, right) => formatter.CompareNames(left.Name, right.Name)));
    }

    private static void Replace(ObservableCollection<ExerciseChoice> collection, IEnumerable<ExerciseChoice> items)
    {
        collection.Clear();
        foreach (ExerciseChoice item in items)
        {
            collection.Add(item);
        }
    }
}

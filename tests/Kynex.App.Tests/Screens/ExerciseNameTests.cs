using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.App.Text;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-040: the UI shows a built-in exercise by the string resource of its key and a custom exercise by the name of
/// the user. The picker finds an exercise by the name that it shows. A stored snapshot does not change.
/// </summary>
public sealed class ExerciseNameTests : IDisposable
{
    private static readonly string s_squat = TranslatedText.Translate("Back squat");

    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task ThePickerShowsABuiltInExerciseByItsResourceName()
    {
        ActiveWorkoutViewModel active = await StartAsync(new TranslatedText());

        await active.OpenPickerCommand.ExecuteAsync();

        ExerciseChoice choice = active.Picker.Results.Single(static item => string.Equals(item.Name, s_squat, StringComparison.Ordinal));
        Assert.Equal("Add " + s_squat, choice.AccessibleName);
        Assert.DoesNotContain(active.Picker.Results, static item => string.Equals(item.Name, "Back squat", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheRecentExercisesShowTheResourceName()
    {
        _ = await _workspace.FinishedWorkoutAsync(sets: 1);
        ActiveWorkoutViewModel active = await StartAsync(new TranslatedText());

        await active.OpenPickerCommand.ExecuteAsync();

        Assert.Equal(s_squat, Assert.Single(active.Picker.RecentChoices).Name);
    }

    [Fact]
    public async Task AnActivityShowsTheResourceNameOfItsBuiltInExercise()
    {
        ActiveWorkoutViewModel active = await StartAsync(new TranslatedText());

        await active.AddExerciseAsync(TestWorkspace.Squat);

        ActivityItem activity = Assert.Single(active.Activities);
        Assert.Equal(s_squat, activity.Name);
        Assert.Equal("Select " + s_squat, activity.SelectName);
    }

    [Fact]
    public async Task ACustomExerciseShowsTheNameThatTheUserGave()
    {
        Assert.Equal(CatalogCommandOutcome.Applied, (await _workspace.Services.Catalog.CreateCustomAsync(Guid.NewGuid(), "Back squat", MeasurementForm.WeightAndReps, TestWorkspace.Cancel)).Outcome);
        ActiveWorkoutViewModel active = await StartAsync(new TranslatedText());
        await active.OpenPickerCommand.ExecuteAsync();

        ExerciseChoice custom = active.Picker.Results.Single(static item => string.Equals(item.Name, "Back squat", StringComparison.Ordinal));
        await custom.PickCommand.ExecuteAsync();

        Assert.Equal("Back squat", Assert.Single(active.Activities).Name);
    }

    [Fact]
    public async Task AnExerciseWithNoResourceShowsItsEnglishName()
    {
        ActiveWorkoutViewModel active = await StartAsync(new FakeText());

        await active.AddExerciseAsync(TestWorkspace.Squat);

        Assert.Equal("Back squat", Assert.Single(active.Activities).Name);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task AnExerciseWithABlankResourceShowsItsEnglishName(string blank)
    {
        ActiveWorkoutViewModel active = await StartAsync(new BlankNameText(blank));

        await active.AddExerciseAsync(TestWorkspace.Squat);

        Assert.Equal("Back squat", Assert.Single(active.Activities).Name);
    }

    [Fact]
    public async Task TheWorkoutDetailShowsTheResourceName()
    {
        ActiveWorkoutViewModel active = await StartAsync(new TranslatedText());
        await active.AddExerciseAsync(TestWorkspace.Squat);

        await active.FinishCommand.ExecuteAsync();
        await active.Confirmation!.ConfirmCommand.ExecuteAsync();

        WorkoutDetailViewModel summary = Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
        Assert.Equal(s_squat, Assert.Single(summary.Activities).Name);
    }

    [Fact]
    public async Task TheCorrectionShowsTheResourceNameInItsActivitiesAndItsPicker()
    {
        ActiveWorkoutViewModel active = await StartAsync(new TranslatedText());
        await active.AddExerciseAsync(TestWorkspace.Squat);
        await active.FinishCommand.ExecuteAsync();
        await active.Confirmation!.ConfirmCommand.ExecuteAsync();
        await Assert.IsType<WorkoutDetailViewModel>(_navigator.Current).EditCommand.ExecuteAsync();
        WorkoutCorrectionViewModel correction = Assert.IsType<WorkoutCorrectionViewModel>(_navigator.Current);

        await correction.OpenPickerCommand.ExecuteAsync();

        Assert.Equal(s_squat, Assert.Single(correction.Activities).Name);
        Assert.Contains(correction.Picker.Results, static choice => string.Equals(choice.Name, s_squat, StringComparison.Ordinal));
        Assert.DoesNotContain(correction.Picker.Results, static choice => string.Equals(choice.Name, "Back squat", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheStoredSnapshotKeepsItsEnglishName()
    {
        ActiveWorkoutViewModel active = await StartAsync(new TranslatedText());

        await active.AddExerciseAsync(TestWorkspace.Squat);

        WorkoutSession stored = (await _workspace.Services.Sessions.FindAsync(active.SessionId, TestWorkspace.Cancel))!;
        ExerciseSnapshot snapshot = Assert.Single(stored.Activities).Exercise!;
        Assert.Equal("Back squat", snapshot.Name);
        Assert.Equal("back-squat", snapshot.BuiltInKey);
    }

    [Fact]
    public async Task ASearchFindsABuiltInExerciseByItsShownNameAndNotByItsEnglishName()
    {
        ActiveWorkoutViewModel active = await StartAsync(new TranslatedText());
        await active.OpenPickerCommand.ExecuteAsync();

        await active.Picker.SearchAsync(s_squat[2..8].ToUpperInvariant());
        string[] byShownName = [.. active.Picker.Results.Select(static item => item.Name)];
        await active.Picker.SearchAsync("squat");
        string[] byEnglishName = [.. active.Picker.Results.Select(static item => item.Name)];

        Assert.Contains(s_squat, byShownName, StringComparer.Ordinal);
        Assert.Empty(byEnglishName);
    }

    [Fact]
    public async Task TheSearchResultsFollowTheOrderOfTheShownNames()
    {
        ActiveWorkoutViewModel active = await StartAsync(new TranslatedText());
        await active.OpenPickerCommand.ExecuteAsync();

        await active.Picker.SearchAsync(string.Empty);

        string[] shown = [.. active.Picker.Results.Select(static item => item.Name)];
        Assert.Equal(BuiltInExercises.All.Count, shown.Length);
        Assert.Equal(shown.Order(StringComparer.Create(CultureInfo.GetCultureInfo("en-US"), ignoreCase: true)), shown, StringComparer.Ordinal);
    }

    [Fact]
    public async Task ASearchFindsACustomExerciseByItsName()
    {
        Assert.Equal(CatalogCommandOutcome.Applied, (await _workspace.Services.Catalog.CreateCustomAsync(Guid.NewGuid(), "Zercher squat", MeasurementForm.WeightAndReps, TestWorkspace.Cancel)).Outcome);
        ActiveWorkoutViewModel active = await StartAsync(new TranslatedText());
        await active.OpenPickerCommand.ExecuteAsync();

        await active.Picker.SearchAsync("zercher");

        Assert.Equal("Zercher squat", Assert.Single(active.Picker.Results).Name);
    }

    private async Task<ActiveWorkoutViewModel> StartAsync(ITextSource text)
    {
        await _navigator.StartAsync(_workspace.Context(_navigator, text)).ConfigureAwait(false);
        await Assert.IsType<TrainViewModel>(_navigator.Current).StartFreeCommand.ExecuteAsync().ConfigureAwait(false);
        return Assert.IsType<ActiveWorkoutViewModel>(_navigator.Current);
    }

    /// <summary>English text with a blank resource for each built-in exercise name.</summary>
    /// <param name="blank">The blank text of each name resource.</param>
    private sealed class BlankNameText(string blank) : ITextSource
    {
        private readonly FakeText _english = new();

        public string Get(string key)
        {
            return TryGet(key, out string? text) ? text : _english.Get(key);
        }

        public bool TryGet(string key, [System.Diagnostics.CodeAnalysis.NotNullWhen(true)] out string? text)
        {
            if (key.StartsWith(TextKey.ExerciseName(string.Empty), StringComparison.Ordinal))
            {
                text = blank;
                return true;
            }

            return _english.TryGet(key, out text);
        }
    }
}

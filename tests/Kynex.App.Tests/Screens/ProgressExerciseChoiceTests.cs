using System;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// AC-039: Progress shows the five exercises of the newest workouts and the selected exercise. The More choice shows
/// each exercise of the period.
/// </summary>
public sealed class ProgressExerciseChoiceTests : IDisposable
{
    private static readonly string[] s_sevenLifts = ["back-squat", "front-squat", "goblet-squat", "bench-press", "incline-dumbbell-press", "dumbbell-bench-press", "overhead-press"];
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task FiveExercisesShowNoMoreChoice()
    {
        await ProgressWorkouts.LiftsAsync(_workspace, "back-squat", "front-squat", "goblet-squat", "bench-press", "deadlift");

        ProgressViewModel progress = await ShowProgressAsync();

        Assert.Equal(5, progress.Exercises.Count);
        Assert.False(progress.HasMoreExercises);
    }

    [Fact]
    public async Task ManyExercisesShowTheFiveNewestAndTheMoreChoiceShowsEachExercise()
    {
        await ProgressWorkouts.LiftsAsync(_workspace, s_sevenLifts);

        ProgressViewModel progress = await ShowProgressAsync();

        Assert.Equal(
            ["Bench press", "Dumbbell bench press", "Goblet squat", "Incline dumbbell press", "Overhead press"],
            progress.Exercises.Select(static exercise => exercise.Label),
            StringComparer.Ordinal);
        Assert.Equal("Overhead press", progress.Exercises.Single(static exercise => exercise.IsSelected).Label);
        Assert.True(progress.HasMoreExercises);

        progress.MoreExercisesCommand.Execute(parameter: null);

        Assert.Equal(
            ["Back squat", "Bench press", "Dumbbell bench press", "Front squat", "Goblet squat", "Incline dumbbell press", "Overhead press"],
            progress.Exercises.Select(static exercise => exercise.Label),
            StringComparer.Ordinal);
        Assert.False(progress.HasMoreExercises);
    }

    [Fact]
    public async Task SixExercisesShowFiveAndTheMoreChoiceShowsTheSixth()
    {
        await ProgressWorkouts.LiftsAsync(_workspace, "back-squat", "front-squat", "goblet-squat", "bench-press", "deadlift", "overhead-press");
        ProgressViewModel progress = await ShowProgressAsync();

        Assert.Equal(5, progress.Exercises.Count);
        Assert.DoesNotContain(progress.Exercises, static exercise => string.Equals(exercise.Label, "Back squat", StringComparison.Ordinal));
        Assert.True(progress.HasMoreExercises);

        progress.MoreExercisesCommand.Execute(parameter: null);

        Assert.Equal(6, progress.Exercises.Count);
        Assert.False(progress.HasMoreExercises);
    }

    [Fact]
    public async Task AnExerciseOfManyNewWorkoutsCountsOnceAmongTheFiveNewest()
    {
        await ProgressWorkouts.LiftsAsync(_workspace, "back-squat", "front-squat", "goblet-squat", "bench-press", "deadlift", "overhead-press", "overhead-press", "overhead-press");

        ProgressViewModel progress = await ShowProgressAsync();

        Assert.Equal(
            ["Bench press", "Deadlift", "Front squat", "Goblet squat", "Overhead press"],
            progress.Exercises.Select(static exercise => exercise.Label),
            StringComparer.Ordinal);
        Assert.True(progress.HasMoreExercises);
    }

    [Fact]
    public async Task AnOlderSelectedExerciseStaysWithTheFiveNewestAfterAPeriodChange()
    {
        await ProgressWorkouts.LiftsAsync(_workspace, s_sevenLifts);
        ProgressViewModel progress = await ShowProgressAsync();
        progress.MoreExercisesCommand.Execute(parameter: null);

        await progress.Exercises[0].SelectCommand.ExecuteAsync();

        Assert.Equal(7, progress.Exercises.Count);
        Assert.Equal("Back squat", progress.Exercises.Single(static exercise => exercise.IsSelected).Label);
        Assert.Equal(["500"], progress.StrengthChart.Bars.Select(static bar => bar.ValueText), StringComparer.Ordinal);

        await progress.Periods[1].SelectCommand.ExecuteAsync();

        Assert.Equal(
            ["Back squat", "Bench press", "Dumbbell bench press", "Goblet squat", "Incline dumbbell press", "Overhead press"],
            progress.Exercises.Select(static exercise => exercise.Label),
            StringComparer.Ordinal);
        Assert.Equal("Back squat", progress.Exercises.Single(static exercise => exercise.IsSelected).Label);
        Assert.True(progress.HasMoreExercises);
    }

    private async Task<ProgressViewModel> ShowProgressAsync()
    {
        await _navigator.StartAsync(_workspace.Context(_navigator)).ConfigureAwait(false);
        await _navigator.ShowTabAsync(Tab.Progress).ConfigureAwait(false);
        return Assert.IsType<ProgressViewModel>(_navigator.Current);
    }
}

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Kynex.App.Formatting;
using Kynex.App.Presentation;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

public sealed class ExercisePickerTests
{
    private static readonly IReadOnlyList<ExerciseDefinition> s_none = [];

    [Fact]
    public async Task AnOlderSearchThatEndsLastDoesNotReplaceTheNewerResults()
    {
        TaskCompletionSource<IReadOnlyList<ExerciseDefinition>> older = new();
        TaskCompletionSource<IReadOnlyList<ExerciseDefinition>> newer = new();
        Queue<TaskCompletionSource<IReadOnlyList<ExerciseDefinition>>> pending = new([older, newer]);
        ExercisePicker picker = Picker(_ => pending.Dequeue().Task);

        Task first = picker.SearchAsync("squ");
        Task second = picker.SearchAsync("bench");
        newer.SetResult([Exercise("Bench press")]);
        await second.ConfigureAwait(true);
        older.SetResult([Exercise("Back squat")]);
        await first.ConfigureAwait(true);

        Assert.Equal("Bench press", Assert.Single(picker.Results).Name);
    }

    [Fact]
    public async Task ASearchShowsItsResults()
    {
        ExercisePicker picker = Picker(_ => Task.FromResult<IReadOnlyList<ExerciseDefinition>>([Exercise("Back squat")]));

        await picker.SearchAsync("squ");

        Assert.Equal("Back squat", Assert.Single(picker.Results).Name);
    }

    [Fact]
    public async Task ASearchWithNoMatchSaysSoAndAnEmptySearchDoesNot()
    {
        ExercisePicker picker = Picker(static _ => Task.FromResult(s_none));

        await picker.SearchAsync(string.Empty).ConfigureAwait(true);
        Assert.False(picker.HasNoResults);

        picker.SearchText = "zzz";
        await picker.SearchAsync("zzz").ConfigureAwait(true);
        Assert.True(picker.HasNoResults);
    }

    private static ExercisePicker Picker(Func<string, Task<IReadOnlyList<ExerciseDefinition>>> search)
    {
        return new ExercisePicker(
            new ValueFormatter(new FakeText(), CultureInfo.GetCultureInfo("en-US")),
            search,
            static () => Task.FromResult(s_none),
            static exercise => new ExerciseChoice(exercise.Name, string.Empty, exercise.Name, new AsyncCommand(static () => Task.CompletedTask)),
            static () => [],
            static () => { },
            static () => { });
    }

    private static ExerciseDefinition Exercise(string name)
    {
        return new ExerciseDefinition(Guid.NewGuid(), name, MeasurementForm.WeightAndReps, BuiltInKey: null, IsArchived: false);
    }
}

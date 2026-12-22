using System;
using System.Diagnostics.CodeAnalysis;
using System.Linq;
using System.Threading.Tasks;
using Kynex.App.Screens;
using Kynex.App.Tests.Support;
using Kynex.App.Text;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Screens;

/// <summary>
/// R11: the name of a strength exercise in a finished workout opens its page. The page shows one metric at a time over all
/// completed workouts, and the best weight for each rep count.
/// </summary>
public sealed class ExerciseScreenTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly Navigator _navigator = new();

    public void Dispose()
    {
        _workspace.Dispose();
    }

    [Fact]
    public async Task ThePageStartsWithTheEstimateAndShowsTheLatestAndTheBest()
    {
        _ = await _workspace.FinishedWorkoutAsync([120m]);
        _workspace.Clock.Advance(TimeSpan.FromDays(3));
        ExerciseViewModel page = await OpenAsync(await _workspace.FinishedWorkoutAsync([90m, 105m]));

        Assert.Equal("Back squat", page.TitleText);
        Assert.Equal(["[MetricEstimatedOneRepMax]", "[MetricTopWeight]", "[MetricVolume]"], page.Metrics.Select(static metric => metric.Name), StringComparer.Ordinal);
        Assert.Equal([true, false, false], page.Metrics.Select(static metric => metric.IsSelected));
        // 105 × (1 + 5 / 30) = 122.5 and 120 × (1 + 5 / 30) = 140.
        Assert.Equal([("Latest · 8 Dec", "122.5 kg"), ("Best · 5 Dec", "140 kg")], page.Values.Select(static line => (line.Label, line.Value)));
        Assert.Equal([140d, 122.5d], page.Chart!.Points.Select(static point => Math.Round(point.Value, 6, MidpointRounding.AwayFromZero)));
        Assert.False(page.IsEmpty);
    }

    [Fact]
    public async Task AnotherMetricChangesTheValuesAndTheChart()
    {
        ExerciseViewModel page = await OpenAsync(await _workspace.FinishedWorkoutAsync([100m, 110m]));

        await page.Metrics[2].SelectCommand.ExecuteAsync();

        Assert.Equal([false, false, true], page.Metrics.Select(static metric => metric.IsSelected));
        Assert.Equal(["1,050 kg", "1,050 kg"], page.Values.Select(static line => line.Value), StringComparer.Ordinal);
        Assert.Equal(1050d, Assert.Single(page.Chart!.Points).Value);

        await page.Metrics[1].SelectCommand.ExecuteAsync();

        Assert.Equal(["110 kg", "110 kg"], page.Values.Select(static line => line.Value), StringComparer.Ordinal);
    }

    [Fact]
    public async Task ThePageShowsTheDisplayUnit()
    {
        await _workspace.Services.Settings.SetDisplayUnitsAsync(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Miles), TestWorkspace.Cancel);
        ExerciseViewModel page = await OpenAsync(await _workspace.FinishedWorkoutAsync([100m]));

        await page.Metrics[1].SelectCommand.ExecuteAsync();

        Assert.Equal("220.46 lb", page.Values[0].Value);
        Assert.Equal(220.46d, Math.Round(Assert.Single(page.Chart!.Points).Value, 2, MidpointRounding.AwayFromZero));
        Assert.Equal("220.46 lb", Assert.Single(page.Records).Value);
    }

    [Fact]
    public async Task TheRecordsShowTheBestWeightOfEachRepCountWithItsDate()
    {
        _ = await _workspace.FinishedWorkoutAsync([100m, 110m]);
        _workspace.Clock.Advance(TimeSpan.FromDays(3));
        ExerciseViewModel page = await OpenAsync(await _workspace.FinishedWorkoutAsync([105m]));

        Assert.True(page.HasRecords);
        DetailLine record = Assert.Single(page.Records);
        Assert.Equal(("5 reps · 5 Dec", "110 kg"), (record.Label, record.Value));
    }

    [Fact]
    public async Task ABodyweightExerciseShowsRepsAndNoRecordsWithoutAnAddedLoad()
    {
        ExerciseViewModel page = await OpenAsync(await _workspace.FinishedBodyweightWorkoutAsync(sets: 3));

        Assert.Equal(["[MetricMostRepetitions]", "[MetricTotalRepetitions]"], page.Metrics.Select(static metric => metric.Name), StringComparer.Ordinal);
        Assert.Equal("8 reps", page.Values[0].Value);
        Assert.False(page.HasRecords);
    }

    [Fact]
    public async Task ACorrectionShowsWhenThePageOpensAgain()
    {
        Guid sessionId = await _workspace.FinishedWorkoutAsync([100m]);
        ExerciseViewModel page = await OpenAsync(sessionId);
        Assert.False(page.IsEmpty);
        Assert.Equal(SessionCommandOutcome.Applied, (await _workspace.Services.Sessions.DeleteAsync(sessionId, TestWorkspace.Cancel)).Outcome);

        await page.ActivateAsync();

        Assert.True(page.IsEmpty);
        Assert.Null(page.Chart);
        Assert.Empty(page.Values);
        Assert.Empty(page.Records);
    }

    [Fact]
    public async Task ACardioActivityOpensItsOwnPage()
    {
        WorkoutSessionCommands sessions = _workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel)).Session!.Id;
        _ = await sessions.AddCardioActivityAsync(sessionId, Guid.NewGuid(), CardioType.Running, TestWorkspace.Cancel);
        _ = await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel);
        await _workspace.WhenSettledAsync();

        WorkoutDetailViewModel detail = await ShowDetailAsync(sessionId);

        await Assert.Single(detail.Activities).OpenCommand!.ExecuteAsync();

        _ = Assert.IsType<CardioViewModel>(_navigator.Current);
    }

    [Fact]
    public async Task AFailedReadSaysSoAndIsNotAnEmptyHistory()
    {
        WorkoutDetailViewModel detail = await ShowDetailAsync(await _workspace.FinishedWorkoutAsync([100m]));
        _ = _workspace.Sessions.FailedReads.Add("read-exercise");

        await Assert.Single(detail.Activities).OpenCommand!.ExecuteAsync();

        ExerciseViewModel page = Assert.IsType<ExerciseViewModel>(_navigator.Current);
        Assert.True(page.HasStatus);
        Assert.False(page.IsEmpty);
    }

    private async Task<ExerciseViewModel> OpenAsync(Guid sessionId)
    {
        WorkoutDetailViewModel detail = await ShowDetailAsync(sessionId).ConfigureAwait(false);
        await Assert.Single(detail.Activities).OpenCommand!.ExecuteAsync().ConfigureAwait(false);
        return Assert.IsType<ExerciseViewModel>(_navigator.Current);
    }

    private async Task<WorkoutDetailViewModel> ShowDetailAsync(Guid sessionId)
    {
        await _navigator.StartAsync(_workspace.Context(_navigator, new PageText())).ConfigureAwait(false);
        await _navigator.ShowDetailAsync(sessionId).ConfigureAwait(false);
        return Assert.IsType<WorkoutDetailViewModel>(_navigator.Current);
    }

    /// <summary>The shared fake text with the texts that only this page shows in English.</summary>
    private sealed class PageText : ITextSource
    {
        private readonly FakeText _shared = new();

        public string Get(string key)
        {
            return Own(key) ?? _shared.Get(key);
        }

        public bool TryGet(string key, [NotNullWhen(true)] out string? text)
        {
            text = Own(key);
            return text is not null || _shared.TryGet(key, out text);
        }

        private static string? Own(string key)
        {
            return key switch
            {
                TextKey.SET_REPS => "{0} reps",
                TextKey.EXERCISE_LATEST => "Latest · {0}",
                TextKey.EXERCISE_BEST => "Best · {0}",
                TextKey.EXERCISE_RECORD => "{0} reps · {1}",
                _ => null,
            };
        }
    }
}

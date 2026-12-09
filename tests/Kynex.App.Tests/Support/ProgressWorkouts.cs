using System;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Support;

/// <summary>The workouts of the Progress view tests.</summary>
internal static class ProgressWorkouts
{
    /// <summary>Two squat workouts, a run with a distance and a run without one, and a workout with heart rate zones.</summary>
    /// <param name="workspace">The workspace.</param>
    /// <returns>A task that completes when the store has each workout.</returns>
    public static async Task RecordAsync(TestWorkspace workspace)
    {
        _ = await workspace.FinishedWorkoutAsync(sets: 2).ConfigureAwait(true);
        workspace.Clock.Advance(TimeSpan.FromDays(1));
        _ = await workspace.FinishedWorkoutAsync(sets: 3).ConfigureAwait(true);
        await RunAsync(workspace, 5000).ConfigureAwait(true);
        workspace.Clock.Advance(TimeSpan.FromDays(1));
        await RunAsync(workspace, metres: null).ConfigureAwait(true);
        await workspace.SaveMaximumAsync(200).ConfigureAwait(true);
        _ = await workspace.FinishedWithReadingsAsync().ConfigureAwait(true);
    }

    /// <summary>One workout for each built-in exercise, a day apart, each with one working set of 100 kg × 5.</summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="slugs">The built-in exercises, the oldest workout first.</param>
    /// <returns>A task that completes when the store has each workout.</returns>
    public static async Task LiftsAsync(TestWorkspace workspace, params string[] slugs)
    {
        WorkoutSessionCommands sessions = workspace.Services.Sessions;
        Assert.True(Weight.TryFromKilograms(100m, out Weight? weight));
        Assert.True(Repetitions.TryFromCount(5, out Repetitions? reps));
        Assert.True(SetMeasurement.TryCreate(MeasurementForm.WeightAndReps, weight, reps, duration: null, out SetMeasurement? measurement));
        foreach (string slug in slugs)
        {
            Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(true)).Session!.Id;
            Guid activityId = Guid.NewGuid();
            Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, BuiltInIds.Of(slug), TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
            workspace.Clock.Advance(TimeSpan.FromMinutes(2));
            Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), measurement, isWarmup: false, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
            Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
            await workspace.WhenSettledAsync().ConfigureAwait(true);
            workspace.Clock.Advance(TimeSpan.FromDays(1));
        }
    }

    private static async Task RunAsync(TestWorkspace workspace, int? metres)
    {
        WorkoutSessionCommands sessions = workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(true)).Session!.Id;
        workspace.Clock.Advance(TimeSpan.FromMinutes(30));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        await workspace.WhenSettledAsync().ConfigureAwait(true);
        Guid run = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.Corrections.AddCardioActivityAsync(sessionId, run, CardioType.Running, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
        Distance? distance = null;
        if (metres is { } value)
        {
            Assert.True(Distance.TryFromMetres(value, out distance));
        }

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.Corrections.RecordCardioAsync(sessionId, run, distance, resistance: null, averageHeartRate: null, peakHeartRate: null, TestWorkspace.Cancel).ConfigureAwait(true)).Outcome);
    }
}

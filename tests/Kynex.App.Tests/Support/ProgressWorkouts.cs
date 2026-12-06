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

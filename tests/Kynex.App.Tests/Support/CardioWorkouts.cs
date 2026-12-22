using System;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Support;

/// <summary>Finished cardio workouts that a test needs in the store of a <see cref="TestWorkspace"/>.</summary>
internal static class CardioWorkouts
{
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");

    /// <summary>A finished workout with one cardio activity over its whole time.</summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="type">The type of the activity.</param>
    /// <param name="time">The time of the activity.</param>
    /// <param name="metres">The distance, or null when it was not recorded.</param>
    /// <param name="beatsPerMinute">The one reading of the sensor, or null for no sensor.</param>
    /// <returns>The workout.</returns>
    public static async Task<Guid> FinishedCardioAsync(this TestWorkspace workspace, CardioType type, TimeSpan time, int? metres, int? beatsPerMinute)
    {
        WorkoutSessionCommands sessions = workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(false)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        _ = await sessions.AddCardioActivityAsync(sessionId, activityId, type, TestWorkspace.Cancel).ConfigureAwait(false);
        _ = await sessions.StartCardioAsync(sessionId, activityId, TestWorkspace.Cancel).ConfigureAwait(false);
        await workspace.WhenSettledAsync().ConfigureAwait(false);
        if (beatsPerMinute is { } beats)
        {
            HeartRateReceipt receipt = new(workspace.Clock.GetUtcNow(), TimeSpan.FromSeconds(1000));
            await workspace.HeartRateStore.AppendAsync(sessionId, HeartRateEntry.Sample(s_strap, beats, SensorContact.Detected, receipt), TestWorkspace.Cancel).ConfigureAwait(false);
        }

        workspace.Clock.Advance(time);
        _ = await sessions.StopCardioAsync(sessionId, activityId, TestWorkspace.Cancel).ConfigureAwait(false);
        if (metres is { } value)
        {
            Assert.True(Distance.TryFromMetres(value, out Distance? distance));
            Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordCardioAsync(sessionId, activityId, distance, resistance: null, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        }

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        await workspace.WhenSettledAsync().ConfigureAwait(false);
        return sessionId;
    }
}

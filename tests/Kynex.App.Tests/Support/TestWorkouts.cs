using System;
using System.Threading.Tasks;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Support;

/// <summary>Workouts that a test needs in the store of a <see cref="TestWorkspace"/>.</summary>
internal static class TestWorkouts
{
    public static async Task<Guid> FinishedWorkoutAsync(this TestWorkspace workspace, int sets)
    {
        WorkoutSessionCommands sessions = workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(false)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, TestWorkspace.Squat, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        for (int index = 0; index < sets; index++)
        {
            workspace.Clock.Advance(TimeSpan.FromMinutes(2));
            Assert.True(Weight.TryFromKilograms(100m, out Weight? weight));
            Assert.True(Repetitions.TryFromCount(5, out Repetitions? reps));
            Assert.True(SetMeasurement.TryCreate(MeasurementForm.WeightAndReps, weight, reps, duration: null, out SetMeasurement? measurement));
            Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), measurement, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        }

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        return sessionId;
    }
}

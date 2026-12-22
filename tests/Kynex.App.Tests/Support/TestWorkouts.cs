using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.App.Tests.Support;

/// <summary>Workouts that a test needs in the store of a <see cref="TestWorkspace"/>.</summary>
internal static class TestWorkouts
{
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");

    /// <summary>
    /// Waits until the recording and then the heart rate capture handled each session change before. A start or a
    /// completion reaches them through an event, and the capture writes the stop entry of a finished workout on its own
    /// queue. A test that reads the store must wait for that entry.
    /// </summary>
    /// <param name="workspace">The workspace.</param>
    /// <returns>A task that completes when both are idle.</returns>
    public static async Task WhenSettledAsync(this TestWorkspace workspace)
    {
        await workspace.Services.Recording.WhenIdleAsync(TestWorkspace.Cancel).ConfigureAwait(false);
        await workspace.Services.HeartRate.WhenIdleAsync(TestWorkspace.Cancel).ConfigureAwait(false);
    }

    public static Task<Guid> FinishedWorkoutAsync(this TestWorkspace workspace, int sets)
    {
        return workspace.FinishedWorkoutAsync([.. Enumerable.Repeat(100m, sets)]);
    }

    /// <summary>A finished workout of back squats with one set of 5 reps for each weight, so the squat has these targets.</summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="kilograms">The weight of each set in kilograms.</param>
    /// <returns>The workout.</returns>
    public static async Task<Guid> FinishedWorkoutAsync(this TestWorkspace workspace, IReadOnlyList<decimal> kilograms)
    {
        WorkoutSessionCommands sessions = workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(false)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, TestWorkspace.Squat, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        foreach (decimal load in kilograms)
        {
            workspace.Clock.Advance(TimeSpan.FromMinutes(2));
            Assert.True(Weight.TryFromKilograms(load, out Weight? weight));
            Assert.True(Repetitions.TryFromCount(5, out Repetitions? reps));
            Assert.True(SetMeasurement.TryCreate(MeasurementForm.WeightAndReps, weight, reps, duration: null, out SetMeasurement? measurement));
            Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), measurement, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        }

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        await workspace.WhenSettledAsync().ConfigureAwait(false);
        return sessionId;
    }

    /// <summary>A finished workout of pull-ups with 8 repetitions and no added load for each set, so the pull-up has these targets.</summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="sets">The number of sets.</param>
    /// <returns>The workout.</returns>
    public static async Task<Guid> FinishedBodyweightWorkoutAsync(this TestWorkspace workspace, int sets)
    {
        WorkoutSessionCommands sessions = workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(false)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, TestWorkspace.PullUp, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        for (int index = 0; index < sets; index++)
        {
            workspace.Clock.Advance(TimeSpan.FromMinutes(2));
            Assert.True(Repetitions.TryFromCount(8, out Repetitions? reps));
            Assert.True(SetMeasurement.TryCreate(MeasurementForm.Bodyweight, weight: null, reps, duration: null, out SetMeasurement? measurement));
            Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), measurement, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        }

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        await workspace.WhenSettledAsync().ConfigureAwait(false);
        return sessionId;
    }

    /// <summary>A finished workout of assisted pull-ups with one set of 8 repetitions and 20 kg of assistance.</summary>
    /// <param name="workspace">The workspace.</param>
    /// <returns>The workout.</returns>
    public static async Task<Guid> FinishedAssistedWorkoutAsync(this TestWorkspace workspace)
    {
        WorkoutSessionCommands sessions = workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(false)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, BuiltInIds.Of("assisted-pull-up"), TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        Assert.True(Weight.TryFromKilograms(20m, out Weight? assistance));
        Assert.True(Repetitions.TryFromCount(8, out Repetitions? reps));
        Assert.True(SetMeasurement.TryCreate(MeasurementForm.AssistedReps, assistance, reps, duration: null, out SetMeasurement? measurement));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), measurement, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        await workspace.WhenSettledAsync().ConfigureAwait(false);
        return sessionId;
    }

    /// <summary>Saves zone settings with an entered maximum heart rate and the default limits.</summary>
    /// <param name="workspace">The workspace.</param>
    /// <param name="maximum">The maximum heart rate in bpm.</param>
    /// <returns>A task that completes when the store saved the settings.</returns>
    public static async Task SaveMaximumAsync(this TestWorkspace workspace, int maximum)
    {
        Assert.True(ZoneSettings.TryCreate(age: null, maximum, ZoneSettings.DefaultPercents, out ZoneSettings? settings));
        await workspace.Services.Settings.SetZoneSettingsAsync(settings, TestWorkspace.Cancel).ConfigureAwait(false);
    }

    /// <summary>A finished workout of 10 s: 150 bpm at 0 s, a disconnect at 2 s, and 165 bpm at 5 s.</summary>
    /// <param name="workspace">The workspace.</param>
    /// <returns>The workout.</returns>
    public static async Task<Guid> FinishedWithReadingsAsync(this TestWorkspace workspace)
    {
        WorkoutSessionCommands sessions = workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(false)).Session!.Id;
        await workspace.WhenSettledAsync().ConfigureAwait(false);
        DateTimeOffset start = workspace.Clock.GetUtcNow();
        HeartRateStore ledger = workspace.HeartRateStore;
        await ledger.AppendAsync(sessionId, HeartRateEntry.Sample(s_strap, 150, SensorContact.Detected, Receipt(start, 0)), TestWorkspace.Cancel).ConfigureAwait(false);
        await ledger.AppendAsync(sessionId, HeartRateEntry.Event(HeartRateEntryKind.Disconnected, s_strap, Receipt(start, 2)), TestWorkspace.Cancel).ConfigureAwait(false);
        await ledger.AppendAsync(sessionId, HeartRateEntry.Sample(s_strap, 165, SensorContact.Detected, Receipt(start, 5)), TestWorkspace.Cancel).ConfigureAwait(false);
        workspace.Clock.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false)).Outcome);
        await workspace.WhenSettledAsync().ConfigureAwait(false);
        return sessionId;
    }

    /// <summary>A finished workout whose ledger has a sensor but no valid reading: the sensor connected and then disconnected.</summary>
    /// <param name="workspace">The workspace.</param>
    /// <returns>The workout.</returns>
    public static async Task<Guid> FinishedWithSensorOnlyAsync(this TestWorkspace workspace)
    {
        Guid sessionId = await workspace.FinishedWorkoutAsync(sets: 1).ConfigureAwait(false);
        DateTimeOffset start = workspace.Clock.GetUtcNow();
        await workspace.HeartRateStore.AppendAsync(sessionId, HeartRateEntry.Event(HeartRateEntryKind.Disconnected, s_strap, Receipt(start, 0)), TestWorkspace.Cancel).ConfigureAwait(false);
        return sessionId;
    }

    /// <summary>A finished workout of 30 min: a warm-up, four intervals and a cool-down, with no reading from 12 to 15 min.</summary>
    /// <param name="workspace">The workspace.</param>
    /// <returns>The workout.</returns>
    public static async Task<Guid> FinishedIntervalWorkoutAsync(this TestWorkspace workspace)
    {
        WorkoutSessionCommands sessions = workspace.Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(TestWorkspace.Cancel).ConfigureAwait(false)).Session!.Id;
        await workspace.WhenSettledAsync().ConfigureAwait(false);
        DateTimeOffset start = workspace.Clock.GetUtcNow();
        for (int second = 0; second < 30 * 60; second += 5)
        {
            if (second is >= 12 * 60 and < 15 * 60)
            {
                continue;
            }

            HeartRateReceipt receipt = new(start.AddSeconds(second), TimeSpan.FromSeconds(1000 + second));
            await workspace.HeartRateStore.AppendAsync(sessionId, HeartRateEntry.Sample(s_strap, Interval(second), SensorContact.Detected, receipt), TestWorkspace.Cancel).ConfigureAwait(false);
        }

        workspace.Clock.Advance(TimeSpan.FromMinutes(30));
        _ = await sessions.CompleteAsync(sessionId, TestWorkspace.Cancel).ConfigureAwait(false);
        await workspace.WhenSettledAsync().ConfigureAwait(false);
        return sessionId;
    }

    private static int Interval(int second)
    {
        double minute = second / 60d;
        if (minute < 6)
        {
            return (int)(100 + (minute * 8));
        }

        if (minute >= 26)
        {
            return (int)(150 - ((minute - 26) * 9));
        }

        double phase = (minute - 6) % 5;
        return phase < 2 ? (int)(158 + (phase * 8)) : (int)(170 - ((phase - 2) * 7));
    }

    private static HeartRateReceipt Receipt(DateTimeOffset start, int seconds)
    {
        return new HeartRateReceipt(start.AddSeconds(seconds), TimeSpan.FromSeconds(1000 + seconds));
    }
}

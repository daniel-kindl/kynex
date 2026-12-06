using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>
/// Two completed workouts on one day, for the correction and deletion tests. The morning workout has two squat sets.
/// The evening workout starts 11 hours later. It has two squat sets, a run and heart rate samples at 0, 10, 20 and 40
/// minutes, and it ends at 40 minutes. The clock is one hour after the end of the evening workout.
/// </summary>
/// <param name="Morning">The morning workout.</param>
/// <param name="Evening">The evening workout.</param>
/// <param name="SquatActivity">The squat activity of the evening workout.</param>
/// <param name="Run">The run of the evening workout.</param>
/// <param name="FirstSet">The first squat set of the evening workout.</param>
/// <param name="SecondSet">The second squat set of the evening workout.</param>
internal sealed record TwoWorkouts(Guid Morning, Guid Evening, Guid SquatActivity, Guid Run, Guid FirstSet, Guid SecondSet)
{
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");

    /// <summary>Gets the built-in back squat.</summary>
    public static Guid Squat => BuiltIn("back-squat");

    /// <summary>Gets the built-in bench press.</summary>
    public static Guid Bench => BuiltIn("bench-press");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    /// <summary>Records the two workouts.</summary>
    /// <param name="store">The test store.</param>
    /// <param name="clock">The clock of the store. The method moves it.</param>
    /// <returns>The identifiers of the workouts.</returns>
    public static async Task<TwoWorkouts> CreateAsync(TestStore store, ManualTimeProvider clock)
    {
        WorkoutSessionCommands sessions = store.Sessions();
        Guid morning = (await sessions.StartAsync(Cancel).ConfigureAwait(false)).Session!.Id;
        Guid morningSquat = Guid.NewGuid();
        Applied(await sessions.AddActivityAsync(morning, morningSquat, Squat, Cancel).ConfigureAwait(false));
        await RecordSetAsync(sessions, clock, morning, morningSquat, Guid.NewGuid()).ConfigureAwait(false);
        await RecordSetAsync(sessions, clock, morning, morningSquat, Guid.NewGuid()).ConfigureAwait(false);
        Applied(await sessions.CompleteAsync(morning, Cancel).ConfigureAwait(false));

        clock.Advance(TimeSpan.FromHours(11));
        Guid evening = (await sessions.StartAsync(Cancel).ConfigureAwait(false)).Session!.Id;
        Guid squat = Guid.NewGuid();
        Guid run = Guid.NewGuid();
        Guid firstSet = Guid.NewGuid();
        Guid secondSet = Guid.NewGuid();
        HeartRateStore heartRate = new(store.Open());
        await heartRate.AppendAsync(evening, HeartRateEntry.Event(HeartRateEntryKind.Connected, s_strap, Receipt(clock)), Cancel).ConfigureAwait(false);
        await AppendSampleAsync(heartRate, clock, evening, 100).ConfigureAwait(false);
        Applied(await sessions.AddActivityAsync(evening, squat, Squat, Cancel).ConfigureAwait(false));
        await RecordSetAsync(sessions, clock, evening, squat, firstSet).ConfigureAwait(false);
        await AppendSampleAsync(heartRate, clock, evening, 130).ConfigureAwait(false);
        await RecordSetAsync(sessions, clock, evening, squat, secondSet).ConfigureAwait(false);
        Applied(await sessions.AddCardioActivityAsync(evening, run, CardioType.Running, Cancel).ConfigureAwait(false));
        Applied(await sessions.StartCardioAsync(evening, run, Cancel).ConfigureAwait(false));
        await AppendSampleAsync(heartRate, clock, evening, 150).ConfigureAwait(false);
        clock.Advance(TimeSpan.FromMinutes(20));
        await AppendSampleAsync(heartRate, clock, evening, 140).ConfigureAwait(false);
        Applied(await sessions.CompleteAsync(evening, Cancel).ConfigureAwait(false));
        clock.Advance(TimeSpan.FromHours(1));
        return new TwoWorkouts(morning, evening, squat, run, firstSet, secondSet);
    }

    private static Guid BuiltIn(string key)
    {
        return BuiltInExercises.All.Single(exercise => string.Equals(exercise.BuiltInKey, key, StringComparison.Ordinal)).Id;
    }

    private static void Applied(SessionCommandResult result)
    {
        Assert.Equal(SessionCommandOutcome.Applied, result.Outcome);
    }

    private static async Task RecordSetAsync(WorkoutSessionCommands sessions, ManualTimeProvider clock, Guid sessionId, Guid activityId, Guid setId)
    {
        clock.Advance(TimeSpan.FromMinutes(10));
        Applied(await sessions.RecordSetAsync(sessionId, activityId, setId, Measurements.Lift(100m, 5), Cancel).ConfigureAwait(false));
    }

    private static Task AppendSampleAsync(HeartRateStore heartRate, ManualTimeProvider clock, Guid sessionId, int beatsPerMinute)
    {
        return heartRate.AppendAsync(sessionId, HeartRateEntry.Sample(s_strap, beatsPerMinute, SensorContact.Detected, Receipt(clock)), Cancel);
    }

    private static HeartRateReceipt Receipt(ManualTimeProvider clock)
    {
        return new HeartRateReceipt(clock.GetUtcNow(), TimeSpan.FromTicks(clock.GetTimestamp()));
    }
}

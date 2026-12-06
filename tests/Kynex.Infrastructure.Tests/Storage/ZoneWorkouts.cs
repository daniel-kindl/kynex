using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

/// <summary>Records finished workouts for the zone tests.</summary>
/// <param name="store">The test store.</param>
/// <param name="clock">The clock of the store. The methods move it.</param>
internal sealed class ZoneWorkouts(TestStore store, ManualTimeProvider clock)
{
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static ZoneSettings Settings(int? age, int? maximum, IReadOnlyList<int>? percents = null)
    {
        Assert.True(ZoneSettings.TryCreate(age, maximum, percents ?? ZoneSettings.DefaultPercents, out ZoneSettings? settings));
        return settings;
    }

    /// <summary>Starts a workout, adds a bench press to a free workout, and completes it 30 minutes later.</summary>
    /// <param name="start">The start command, or null for a free workout.</param>
    /// <returns>The workout.</returns>
    public async Task<Guid> FinishedAsync(Func<WorkoutSessionCommands, Task<SessionCommandResult>>? start = null)
    {
        WorkoutSessionCommands sessions = store.Sessions();
        SessionCommandResult started = await (start ?? (static commands => commands.StartAsync(Cancel)))(sessions).ConfigureAwait(false);
        Assert.Equal(SessionCommandOutcome.Applied, started.Outcome);
        Guid sessionId = started.Session!.Id;
        if (start is null)
        {
            Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, Guid.NewGuid(), TwoWorkouts.Bench, Cancel).ConfigureAwait(false)).Outcome);
        }

        clock.Advance(TimeSpan.FromMinutes(30));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, Cancel).ConfigureAwait(false)).Outcome);
        clock.Advance(TimeSpan.FromHours(1));
        return sessionId;
    }

    /// <summary>A workout of 10 s with a sample of 150 bpm at 0 s, a disconnect at 2 s and a sample of 165 bpm at 5 s.</summary>
    /// <returns>The workout.</returns>
    public async Task<Guid> FinishedWithSamplesAsync()
    {
        WorkoutSessionCommands sessions = store.Sessions();
        Guid sessionId = (await sessions.StartAsync(Cancel).ConfigureAwait(false)).Session!.Id;
        HeartRateStore heartRate = new(store.Open());
        DateTimeOffset start = clock.GetUtcNow();
        await heartRate.AppendAsync(sessionId, HeartRateEntry.Sample(s_strap, 150, SensorContact.Detected, new HeartRateReceipt(start, TimeSpan.FromSeconds(100))), Cancel).ConfigureAwait(false);
        await heartRate.AppendAsync(sessionId, HeartRateEntry.Event(HeartRateEntryKind.Disconnected, s_strap, new HeartRateReceipt(start.AddSeconds(2), TimeSpan.FromSeconds(102))), Cancel).ConfigureAwait(false);
        await heartRate.AppendAsync(sessionId, HeartRateEntry.Sample(s_strap, 165, SensorContact.Detected, new HeartRateReceipt(start.AddSeconds(5), TimeSpan.FromSeconds(105))), Cancel).ConfigureAwait(false);
        clock.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, Cancel).ConfigureAwait(false)).Outcome);
        clock.Advance(TimeSpan.FromHours(1));
        return sessionId;
    }
}

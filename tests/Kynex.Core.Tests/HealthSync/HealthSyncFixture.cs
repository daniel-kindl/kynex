using System;
using System.Linq;
using Kynex.Core.HealthSync;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.HealthSync;

/// <summary>A sync with a fake Health Connect, an in-memory store, a manual clock and a recording listener.</summary>
internal sealed class HealthSyncFixture : IDisposable
{
    public static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.FromHours(1));

    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");

    public HealthSyncFixture()
    {
        Sync = NewSync();
    }

    public ManualTimeProvider Clock { get; } = new(T0.AddHours(2));

    public FakeHealthPlatform Platform { get; } = new();

    public MemoryHealthSyncStore Store { get; } = new();

    public RecordingHealthListener Listener { get; } = new();

    public HealthConnectSync Sync { get; }

    /// <summary>A completed strength workout from 18:00 to 18:40 with a pause from 18:20 to 18:25.</summary>
    /// <param name="number">Makes the identifier, so the workouts sort in this order.</param>
    /// <returns>The workout.</returns>
    public static WorkoutSession Workout(int number)
    {
        WorkoutSession session = WorkoutSession.CreateDraft(new Guid(0x0193a5f0, 0x0000, 0x7000, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, (byte)number));
        Assert.Equal(SessionChange.Applied, session.AddActivity(Guid.NewGuid(), BuiltInExercises.All[0]));
        Assert.Equal(SessionChange.Applied, session.Start(T0));
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddMinutes(20)));
        Assert.Equal(SessionChange.Applied, session.Resume(T0.AddMinutes(25)));
        Assert.Equal(SessionChange.Applied, session.Complete(T0.AddMinutes(40)));
        return session;
    }

    public static HeartRateEntry Sample(int seconds, int beatsPerMinute)
    {
        return HeartRateEntry.Sample(s_strap, beatsPerMinute, SensorContact.Detected, new HeartRateReceipt(T0.AddSeconds(seconds), TimeSpan.FromSeconds(1000 + seconds)));
    }

    public static HeartRateEntry[] Samples(int count)
    {
        return [.. Enumerable.Range(0, count).Select(static second => Sample(second, 120))];
    }

    public static string[] Ids(Guid sessionId, int heartRateRecords)
    {
        return [.. HealthRecordMapping.Keys(sessionId, heartRateRecords).Select(static key => key.ClientRecordId)];
    }

    public HealthConnectSync NewSync()
    {
        return new HealthConnectSync(Platform, Store, Clock, Listener);
    }

    public WorkoutSession Add(WorkoutSession session, params HeartRateEntry[] ledger)
    {
        Store.Add(session, ledger);
        return session;
    }

    public void Dispose()
    {
        Sync.Dispose();
    }
}

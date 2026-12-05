using System;
using System.Linq;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.HeartRate;

/// <summary>
/// AC-012 and invariant 3: the inclusion window of a workout selects the heart rate samples inside its active periods.
/// A corrected workout time moves the window. It never changes a ledger entry.
/// </summary>
public sealed class HeartRateWindowTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.FromHours(1));
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");

    [Fact]
    public void TheWindowHasTheSamplesInsideTheActivePeriods()
    {
        WorkoutSession session = WorkoutWithAPause();
        HeartRateEntry[] ledger = Ledger();

        Assert.Equal([0, 600, 1500, 2399], Seconds(HeartRateWindow.Samples(session, ledger)));
    }

    [Fact]
    public void ACorrectedTimeMovesTheWindowAndKeepsEachLedgerEntry()
    {
        WorkoutSession session = WorkoutWithAPause();
        HeartRateEntry[] ledger = Ledger();
        HeartRateEntry[] before = [.. ledger];

        Assert.Equal(SessionChange.Applied, session.Correct(edit => edit.MoveTimes(T0.AddMinutes(10), T0.AddMinutes(50))));

        Assert.Equal([600, 1320, 1500, 2399, 2400], Seconds(HeartRateWindow.Samples(session, ledger)));
        Assert.Equal(before, ledger);
    }

    [Fact]
    public void AnOpenActivePeriodHasEachSampleFromItsStart()
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.Start(T0.AddMinutes(30)));

        Assert.Equal([2399, 2400], Seconds(HeartRateWindow.Samples(session, Ledger())));
    }

    [Fact]
    public void ADraftHasAnEmptyWindow()
    {
        Assert.Empty(HeartRateWindow.Samples(WorkoutSession.CreateDraft(Guid.NewGuid()), Ledger()));
    }

    /// <summary>A workout from 18:00 to 18:40 with a pause from 18:20 to 18:25.</summary>
    private static WorkoutSession WorkoutWithAPause()
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.Start(T0));
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddMinutes(20)));
        Assert.Equal(SessionChange.Applied, session.Resume(T0.AddMinutes(25)));
        Assert.Equal(SessionChange.Applied, session.Complete(T0.AddMinutes(40)));
        return session;
    }

    /// <summary>
    /// Samples before the start, at the start, inside, in the pause, after the pause, just before the end and at the
    /// end. The sensor events are never samples.
    /// </summary>
    private static HeartRateEntry[] Ledger()
    {
        return
        [
            Sample(-60, 90),
            HeartRateEntry.Event(HeartRateEntryKind.Connected, s_strap, Receipt(0)),
            Sample(0, 95),
            Sample(600, 130),
            Sample(1320, 100),
            Sample(1500, 140),
            Sample(2399, 150),
            Sample(2400, 120),
            HeartRateEntry.Event(HeartRateEntryKind.Stopped, sensor: null, Receipt(2400)),
        ];
    }

    private static HeartRateEntry Sample(int seconds, int beatsPerMinute)
    {
        return HeartRateEntry.Sample(s_strap, beatsPerMinute, SensorContact.Detected, Receipt(seconds));
    }

    private static HeartRateReceipt Receipt(int seconds)
    {
        return new HeartRateReceipt(T0.AddSeconds(seconds), TimeSpan.FromSeconds(1000 + seconds));
    }

    private static int[] Seconds(System.Collections.Generic.IEnumerable<HeartRateEntry> samples)
    {
        return [.. samples.Select(static sample => (int)(sample.Receipt.Utc - T0).TotalSeconds)];
    }
}

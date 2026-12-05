using System;
using Kynex.Core.HeartRate;
using Xunit;

namespace Kynex.Core.Tests.HeartRate;

/// <summary>AC-020 and invariant 5: a recording that ended with no stop shows as a gap. Kynex never fills it.</summary>
public sealed class HeartRateInterruptionTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");

    [Fact]
    public void EachInterruptionIsAGapFromTheEntryBeforeItToTheInterruption()
    {
        HeartRateEntry[] ledger =
        [
            Event(HeartRateEntryKind.Connected, 0),
            Sample(1),
            Sample(2),
            Event(HeartRateEntryKind.Interrupted, 60),
            Event(HeartRateEntryKind.Connected, 61),
            Event(HeartRateEntryKind.Stale, 70),
            Event(HeartRateEntryKind.Interrupted, 300),
        ];

        Assert.Equal(
            [new HeartRateInterruption(T0.AddSeconds(2), T0.AddSeconds(60)), new HeartRateInterruption(T0.AddSeconds(70), T0.AddSeconds(300))],
            HeartRateInterruption.Find(ledger));
    }

    [Fact]
    public void ALedgerWithNoInterruptionHasNoGap()
    {
        HeartRateEntry[] ledger = [Event(HeartRateEntryKind.Connected, 0), Sample(1), Event(HeartRateEntryKind.Disconnected, 2), Event(HeartRateEntryKind.Stopped, 3)];

        Assert.Empty(HeartRateInterruption.Find(ledger));
        Assert.Empty(HeartRateInterruption.Find([]));
    }

    [Fact]
    public void AnInterruptionWithNoEntryBeforeItHasNoKnownStartAndIsLeftOut()
    {
        Assert.Empty(HeartRateInterruption.Find([Event(HeartRateEntryKind.Interrupted, 5)]));
    }

    private static HeartRateEntry Event(HeartRateEntryKind kind, int second)
    {
        return HeartRateEntry.Event(kind, s_strap, Receipt(second));
    }

    private static HeartRateEntry Sample(int second)
    {
        return HeartRateEntry.Sample(s_strap, 120, SensorContact.Detected, Receipt(second));
    }

    private static HeartRateReceipt Receipt(int second)
    {
        return new HeartRateReceipt(T0.AddSeconds(second), TimeSpan.FromSeconds(second));
    }
}

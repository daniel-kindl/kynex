using System;
using Kynex.Core.HeartRate;
using Xunit;

namespace Kynex.Core.Tests.HeartRate;

public sealed class HeartRateEntryTests
{
    private static readonly HeartRateSensor s_sensor = new("A0:B1:C2:D3:E4:F5", "Strap");
    private static readonly HeartRateReceipt s_receipt = new(new DateTimeOffset(2026, 12, 5, 18, 0, 0, TimeSpan.Zero), TimeSpan.FromSeconds(10));

    [Fact]
    public void ASampleKeepsTheRawValueTheContactTheSourceAndTheReceipt()
    {
        HeartRateEntry sample = HeartRateEntry.Sample(s_sensor, 0, SensorContact.NotDetected, s_receipt);

        Assert.Equal(HeartRateEntryKind.Sample, sample.Kind);
        Assert.Equal(0, sample.BeatsPerMinute);
        Assert.Equal(SensorContact.NotDetected, sample.Contact);
        Assert.Equal(s_sensor, sample.Sensor);
        Assert.Equal(s_receipt, sample.Receipt);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(65536)]
    public void ASampleOutsideTheSixteenBitRangeIsRefused(int beatsPerMinute)
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => HeartRateEntry.Sample(s_sensor, beatsPerMinute, SensorContact.Detected, s_receipt));
    }

    [Fact]
    public void AnEventHasNoValueAndNoContact()
    {
        HeartRateEntry disconnected = HeartRateEntry.Event(HeartRateEntryKind.Disconnected, s_sensor, s_receipt);

        Assert.Null(disconnected.BeatsPerMinute);
        Assert.Null(disconnected.Contact);
    }

    [Fact]
    public void AnEventCanHaveNoSensor()
    {
        Assert.Null(HeartRateEntry.Event(HeartRateEntryKind.PermissionDenied, sensor: null, s_receipt).Sensor);
    }

    [Theory]
    [InlineData(HeartRateEntryKind.Sample)]
    [InlineData((HeartRateEntryKind)99)]
    public void AnEventOfAnotherKindIsRefused(HeartRateEntryKind kind)
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => HeartRateEntry.Event(kind, s_sensor, s_receipt));
    }

    [Fact]
    public void AnUndefinedContactIsRefused()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => HeartRateEntry.Sample(s_sensor, 100, (SensorContact)9, s_receipt));
    }

    [Theory]
    [InlineData("")]
    [InlineData(" ")]
    public void ASensorNeedsAnAddress(string address)
    {
        _ = Assert.Throws<ArgumentException>(() => new HeartRateSensor(address, "Strap"));
    }

    [Fact]
    public void ASensorCanHaveNoName()
    {
        Assert.Equal(string.Empty, new HeartRateSensor("A0:B1:C2:D3:E4:F5", string.Empty).Name);
    }

    [Fact]
    public void ATooLongSensorValueIsRefused()
    {
        _ = Assert.Throws<ArgumentException>(() => new HeartRateSensor(new string('A', 65), "Strap"));
        _ = Assert.Throws<ArgumentException>(() => new HeartRateSensor("A0", new string('n', 249)));
    }
}

using System;
using Kynex.Core.HeartRate;
using Xunit;

namespace Kynex.Core.Tests;

/// <summary>Tests the Bluetooth GATT Heart Rate Measurement characteristic (0x2A37) decoder.</summary>
public sealed class HeartRateMeasurementTests
{
    [Fact]
    public void ParsesAnEightBitHeartRate()
    {
        bool parsed = HeartRateMeasurement.TryParse([0x00, 72], out HeartRateMeasurement? measurement);

        Assert.True(parsed);
        Assert.Equal(72, measurement!.BeatsPerMinute);
        Assert.Equal(SensorContact.NotSupported, measurement.SensorContact);
        Assert.Null(measurement.EnergyExpendedKilojoules);
        Assert.Empty(measurement.RrIntervals);
    }

    [Fact]
    public void ParsesASixteenBitHeartRateInLittleEndianOrder()
    {
        bool parsed = HeartRateMeasurement.TryParse([0x01, 0x2C, 0x01], out HeartRateMeasurement? measurement);

        Assert.True(parsed);
        Assert.Equal(300, measurement!.BeatsPerMinute);
    }

    [Theory]
    [InlineData(0x00, SensorContact.NotSupported)]
    [InlineData(0x02, SensorContact.NotSupported)]
    [InlineData(0x04, SensorContact.NotDetected)]
    [InlineData(0x06, SensorContact.Detected)]
    public void ReadsTheSensorContactStatus(byte flags, SensorContact expected)
    {
        bool parsed = HeartRateMeasurement.TryParse([flags, 60], out HeartRateMeasurement? measurement);

        Assert.True(parsed);
        Assert.Equal(expected, measurement!.SensorContact);
    }

    [Fact]
    public void ReadsEnergyExpendedAndRrIntervalsAfterTheHeartRate()
    {
        // Flags: energy present (0x08) and RR present (0x10).
        // Energy 0x0102 = 258 kJ. RR 1024/1024 s and 512/1024 s.
        byte[] payload = [0x18, 80, 0x02, 0x01, 0x00, 0x04, 0x00, 0x02];

        bool parsed = HeartRateMeasurement.TryParse(payload, out HeartRateMeasurement? measurement);

        Assert.True(parsed);
        Assert.Equal(80, measurement!.BeatsPerMinute);
        Assert.Equal(258, measurement.EnergyExpendedKilojoules);
        Assert.Equal([TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(0.5)], measurement.RrIntervals);
    }

    [Theory]
    [InlineData(new byte[0])]
    [InlineData(new byte[] { 0x00 })]
    [InlineData(new byte[] { 0x01, 0x2C })]
    [InlineData(new byte[] { 0x08, 80, 0x02 })]
    [InlineData(new byte[] { 0x10, 80 })]
    [InlineData(new byte[] { 0x10, 80, 0x00, 0x04, 0x00 })]
    public void RejectsATruncatedPayload(byte[] payload)
    {
        bool parsed = HeartRateMeasurement.TryParse(payload, out HeartRateMeasurement? measurement);

        Assert.False(parsed);
        Assert.Null(measurement);
    }
}

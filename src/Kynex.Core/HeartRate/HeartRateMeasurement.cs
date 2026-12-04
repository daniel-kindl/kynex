using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Kynex.Core.HeartRate;

/// <summary>One decoded Bluetooth Heart Rate Measurement (characteristic 0x2A37).</summary>
/// <param name="BeatsPerMinute">The heart rate in beats per minute.</param>
/// <param name="SensorContact">The skin-contact status that the sensor reports.</param>
/// <param name="EnergyExpendedKilojoules">The energy expended in kilojoules, or null when the packet has no value.</param>
/// <param name="RrIntervals">The RR intervals in the packet, in order.</param>
public sealed record HeartRateMeasurement(
    int BeatsPerMinute,
    SensorContact SensorContact,
    int? EnergyExpendedKilojoules,
    IReadOnlyList<TimeSpan> RrIntervals)
{
    private const byte SIXTEEN_BIT_VALUE_FLAG = 0x01;
    private const byte CONTACT_DETECTED_FLAG = 0x02;
    private const byte CONTACT_SUPPORTED_FLAG = 0x04;
    private const byte ENERGY_EXPENDED_FLAG = 0x08;
    private const byte RR_INTERVAL_FLAG = 0x10;
    private const double RR_INTERVAL_UNITS_PER_SECOND = 1024.0;

    /// <summary>Decodes a measurement payload.</summary>
    /// <param name="payload">The characteristic value.</param>
    /// <param name="measurement">The decoded measurement, or null when the payload is truncated.</param>
    /// <returns>True when the payload is complete; otherwise false.</returns>
    public static bool TryParse(ReadOnlySpan<byte> payload, [NotNullWhen(true)] out HeartRateMeasurement? measurement)
    {
        measurement = null;
        if (payload.IsEmpty)
        {
            return false;
        }

        byte flags = payload[0];
        ReadOnlySpan<byte> rest = payload[1..];

        int beatsPerMinute;
        if ((flags & SIXTEEN_BIT_VALUE_FLAG) != 0)
        {
            if (!TryReadUInt16(ref rest, out beatsPerMinute))
            {
                return false;
            }
        }
        else
        {
            if (rest.IsEmpty)
            {
                return false;
            }

            beatsPerMinute = rest[0];
            rest = rest[1..];
        }

        int? energy = null;
        if ((flags & ENERGY_EXPENDED_FLAG) != 0)
        {
            if (!TryReadUInt16(ref rest, out int energyValue))
            {
                return false;
            }

            energy = energyValue;
        }

        List<TimeSpan> rrIntervals = [];
        if ((flags & RR_INTERVAL_FLAG) != 0)
        {
            if (rest.IsEmpty || rest.Length % 2 != 0)
            {
                return false;
            }

            while (TryReadUInt16(ref rest, out int rrValue))
            {
                rrIntervals.Add(TimeSpan.FromSeconds(rrValue / RR_INTERVAL_UNITS_PER_SECOND));
            }
        }

        measurement = new HeartRateMeasurement(beatsPerMinute, ReadContact(flags), energy, rrIntervals);
        return true;
    }

    private static SensorContact ReadContact(byte flags)
    {
        bool supported = (flags & CONTACT_SUPPORTED_FLAG) != 0;
        bool detected = (flags & CONTACT_DETECTED_FLAG) != 0;
        return (supported, detected) switch
        {
            (false, _) => SensorContact.NotSupported,
            (true, true) => SensorContact.Detected,
            (true, false) => SensorContact.NotDetected,
        };
    }

    private static bool TryReadUInt16(ref ReadOnlySpan<byte> source, out int value)
    {
        if (source.Length < 2)
        {
            value = 0;
            return false;
        }

        value = BinaryPrimitives.ReadUInt16LittleEndian(source);
        source = source[2..];
        return true;
    }
}

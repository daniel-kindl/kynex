using System;
using System.Buffers.Binary;
using System.Collections.Generic;
using System.Diagnostics.CodeAnalysis;

namespace Kynex.Core.HeartRate;

/// <summary>One decoded Bluetooth Heart Rate Measurement (characteristic 0x2A37).</summary>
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

    /// <summary>Decodes a measurement payload. Returns false for a truncated payload.</summary>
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
        return (flags & CONTACT_SUPPORTED_FLAG) == 0 ? SensorContact.NotSupported
            : (flags & CONTACT_DETECTED_FLAG) != 0 ? SensorContact.Detected
            : SensorContact.NotDetected;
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

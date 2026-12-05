using System;

namespace Kynex.Core.HeartRate;

/// <summary>
/// One entry in the heart rate ledger of a session: a sample or a sensor event. An entry is an immutable source
/// observation (invariant 3). The ledger order is the order of receipt.
/// </summary>
public sealed record HeartRateEntry
{
    private const int MAXIMUM_RAW_VALUE = ushort.MaxValue;

    private HeartRateEntry(HeartRateEntryKind kind, HeartRateSensor? sensor, HeartRateReceipt receipt, int? beatsPerMinute, SensorContact? contact)
    {
        Kind = kind;
        Sensor = sensor;
        Receipt = receipt;
        BeatsPerMinute = beatsPerMinute;
        Contact = contact;
    }

    /// <summary>Gets the kind of the entry.</summary>
    public HeartRateEntryKind Kind { get; }

    /// <summary>Gets the sensor of the entry, or null for an event that has no sensor.</summary>
    public HeartRateSensor? Sensor { get; }

    /// <summary>Gets the time at which the phone received the entry.</summary>
    public HeartRateReceipt Receipt { get; }

    /// <summary>Gets the raw heart rate of a sample as the sensor sent it, or null for an event.</summary>
    public int? BeatsPerMinute { get; }

    /// <summary>Gets the skin contact of a sample, or null for an event.</summary>
    public SensorContact? Contact { get; }

    /// <summary>Creates a sample. Kynex keeps the raw value: the analytics decide which values are valid.</summary>
    /// <param name="sensor">The sensor that sent the value.</param>
    /// <param name="beatsPerMinute">The raw value, from 0 to 65535.</param>
    /// <param name="contact">The skin contact that the sensor reported.</param>
    /// <param name="receipt">The receipt time.</param>
    /// <returns>The sample.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value or the contact is not valid.</exception>
    public static HeartRateEntry Sample(HeartRateSensor sensor, int beatsPerMinute, SensorContact contact, HeartRateReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(sensor);
        ArgumentNullException.ThrowIfNull(receipt);
        ArgumentOutOfRangeException.ThrowIfNegative(beatsPerMinute);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(beatsPerMinute, MAXIMUM_RAW_VALUE);
        return Enum.IsDefined(contact)
            ? new HeartRateEntry(HeartRateEntryKind.Sample, sensor, receipt, beatsPerMinute, contact)
            : throw new ArgumentOutOfRangeException(nameof(contact), contact, "The sensor contact is not defined.");
    }

    /// <summary>Creates a sensor event.</summary>
    /// <param name="kind">The kind of the event. It must not be <see cref="HeartRateEntryKind.Sample"/>.</param>
    /// <param name="sensor">The sensor of the event, or null when the event has no sensor.</param>
    /// <param name="receipt">The time of the event.</param>
    /// <returns>The event.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The kind is a sample or is not defined.</exception>
    public static HeartRateEntry Event(HeartRateEntryKind kind, HeartRateSensor? sensor, HeartRateReceipt receipt)
    {
        ArgumentNullException.ThrowIfNull(receipt);
        return kind != HeartRateEntryKind.Sample && Enum.IsDefined(kind)
            ? new HeartRateEntry(kind, sensor, receipt, beatsPerMinute: null, contact: null)
            : throw new ArgumentOutOfRangeException(nameof(kind), kind, "The kind is not a sensor event.");
    }
}

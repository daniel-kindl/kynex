using System;

namespace Kynex.Core.HeartRate;

/// <summary>
/// A BLE heart rate sensor. The address identifies it, so Kynex can connect to the same sensor again. The name is the
/// name that the sensor advertises, for the user only. Kynex keeps both only in the local store, never in a log.
/// </summary>
public sealed record HeartRateSensor
{
    private const int MAXIMUM_ADDRESS_LENGTH = 64;

    private const int MAXIMUM_NAME_LENGTH = 248;

    /// <summary>Creates a sensor.</summary>
    /// <param name="address">The address that identifies the sensor. It must not be blank.</param>
    /// <param name="name">The advertised name, or an empty text when the sensor has no name.</param>
    /// <exception cref="ArgumentException">The address is blank, or a value is too long.</exception>
    public HeartRateSensor(string address, string name)
    {
        Address = address;
        Name = name;
    }

    /// <summary>Creates a sensor that a scan found. A name that is too long is cut to the limit of the store.</summary>
    /// <param name="address">The address that identifies the sensor.</param>
    /// <param name="name">The advertised name, or null when the sensor advertises no name.</param>
    /// <returns>The sensor.</returns>
    /// <exception cref="ArgumentException">The address is blank or too long.</exception>
    public static HeartRateSensor Advertised(string address, string? name)
    {
        string shown = name ?? string.Empty;
        if (shown.Length > MAXIMUM_NAME_LENGTH)
        {
            // Cut before a low surrogate, so the name never keeps half of a character.
            int length = char.IsLowSurrogate(shown[MAXIMUM_NAME_LENGTH]) ? MAXIMUM_NAME_LENGTH - 1 : MAXIMUM_NAME_LENGTH;
            shown = shown[..length];
        }

        return new HeartRateSensor(address, shown);
    }

    /// <summary>Gets the address that identifies the sensor.</summary>
    /// <exception cref="ArgumentException">The address is blank or longer than 64 characters.</exception>
    public string Address
    {
        get;
        init
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(value);
            field = value.Length <= MAXIMUM_ADDRESS_LENGTH ? value : throw new ArgumentException("The sensor address is too long.", nameof(value));
        }
    }

    /// <summary>Gets the advertised name. It is empty when the sensor has no name.</summary>
    /// <exception cref="ArgumentException">The name is longer than 248 characters.</exception>
    public string Name
    {
        get;
        init
        {
            ArgumentNullException.ThrowIfNull(value);
            field = value.Length <= MAXIMUM_NAME_LENGTH ? value : throw new ArgumentException("The sensor name is too long.", nameof(value));
        }
    }
}

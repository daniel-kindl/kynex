using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;

namespace Kynex.Core.HeartRate;

/// <summary>
/// The BLE heart rate sensors of the phone. The Android host implements it with the standard Heart Rate Service
/// (0x180D) and the Heart Rate Measurement characteristic (0x2A37).
/// </summary>
public interface IHeartRateSource
{
    /// <summary>Gets whether the phone can use a sensor now.</summary>
    HeartRateAvailability Availability { get; }

    /// <summary>Finds the sensors that advertise the Heart Rate Service, each one once, until the token cancels.</summary>
    /// <param name="cancellationToken">Ends the search.</param>
    /// <returns>The sensors, in the order in which the phone found them. A failed scan ends the search and does not throw.</returns>
    IAsyncEnumerable<HeartRateSensor> FindAsync(CancellationToken cancellationToken);

    /// <summary>
    /// Connects to a sensor and subscribes to its measurement notifications. Dispose the result to disconnect. The
    /// observer then gets no more calls that matter: Kynex ignores a late call.
    /// </summary>
    /// <param name="sensor">The sensor.</param>
    /// <param name="observer">Receives the notifications and the disconnect.</param>
    /// <param name="cancellationToken">Cancels the attempt.</param>
    /// <returns>The connection, or null when the attempt failed. A failed attempt does not throw.</returns>
    Task<IAsyncDisposable?> ConnectAsync(HeartRateSensor sensor, IHeartRateObserver observer, CancellationToken cancellationToken);
}

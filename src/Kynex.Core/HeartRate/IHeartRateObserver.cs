using System;

namespace Kynex.Core.HeartRate;

/// <summary>Receives the notifications of one connection to a heart rate sensor. A call can come from any thread.</summary>
public interface IHeartRateObserver
{
    /// <summary>Receives the value of one Heart Rate Measurement notification (0x2A37), as the sensor sent it.</summary>
    /// <param name="payload">The characteristic value. The observer copies it before the call returns.</param>
    void OnMeasurement(ReadOnlySpan<byte> payload);

    /// <summary>Reports that the connection ended without a request from Kynex.</summary>
    void OnDisconnected();
}

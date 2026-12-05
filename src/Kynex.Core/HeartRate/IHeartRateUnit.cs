using System;
using System.Collections.Generic;

namespace Kynex.Core.HeartRate;

/// <summary>Reads and writes the heart rate ledger and the preferred sensor inside the transaction of a unit.</summary>
public interface IHeartRateUnit
{
    /// <summary>
    /// Adds an entry at the end of the heart rate ledger of a session. The store has no command that changes or
    /// removes an entry: a session edit never changes the ledger (invariant 3).
    /// </summary>
    /// <param name="sessionId">The session. It must exist.</param>
    /// <param name="entry">The entry.</param>
    void AppendHeartRate(Guid sessionId, HeartRateEntry entry);

    /// <summary>Reads the heart rate ledger of a session in the order of receipt.</summary>
    /// <param name="sessionId">The session.</param>
    /// <returns>The entries, or an empty list when the session has none.</returns>
    IReadOnlyList<HeartRateEntry> ReadHeartRate(Guid sessionId);

    /// <summary>Reads only the last entry of the heart rate ledger of a session.</summary>
    /// <param name="sessionId">The session.</param>
    /// <returns>The last entry, or null when the session has none.</returns>
    HeartRateEntry? FindLastHeartRate(Guid sessionId);

    /// <summary>Reads the sensor that the user prefers.</summary>
    /// <returns>The sensor, or null when the user has not selected one.</returns>
    HeartRateSensor? FindPreferredSensor();

    /// <summary>Saves the sensor that the user prefers, in place of the one before.</summary>
    /// <param name="sensor">The sensor.</param>
    void SavePreferredSensor(HeartRateSensor sensor);

    /// <summary>Forgets the preferred sensor. The ledger keeps its entries.</summary>
    void ForgetPreferredSensor();
}

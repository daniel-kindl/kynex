using System;
using System.Collections.Generic;

namespace Kynex.Core.Progress;

/// <summary>Reads and writes the zone settings and the zone views of workouts inside the transaction of a unit.</summary>
public interface IZoneUnit
{
    /// <summary>Reads the zone settings that the user saved.</summary>
    /// <returns>The settings, or null when the user saved none.</returns>
    ZoneSettings? FindZoneSettings();

    /// <summary>Saves the zone settings in place of the ones before. No zone view changes.</summary>
    /// <param name="settings">The settings.</param>
    void SaveZoneSettings(ZoneSettings settings);

    /// <summary>Reads the zone views of a workout.</summary>
    /// <param name="sessionId">The workout.</param>
    /// <returns>The views by revision, or an empty list when the workout has none.</returns>
    IReadOnlyList<SessionZoneView> ReadZoneViews(Guid sessionId);

    /// <summary>
    /// Adds a zone view to a workout. The store has no command that changes or removes a view: only the deletion of the
    /// workout removes them.
    /// </summary>
    /// <param name="sessionId">The workout. It must exist.</param>
    /// <param name="view">The view, with a revision that the workout does not have.</param>
    void AddZoneView(Guid sessionId, SessionZoneView view);
}

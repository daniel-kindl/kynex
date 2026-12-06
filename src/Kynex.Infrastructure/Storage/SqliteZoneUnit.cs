using System;
using System.Collections.Generic;
using Kynex.Core.Progress;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>
/// The heart rate zone settings and zone views inside one SQLite transaction. It builds on the schedule unit, and the
/// session unit builds on it, so that each unit has one transaction and the session unit does not couple to the zone types.
/// </summary>
/// <param name="connection">The open connection.</param>
/// <param name="transaction">The transaction of the unit.</param>
internal abstract class SqliteZoneUnit(SqliteConnection connection, SqliteTransaction transaction)
    : SqliteScheduleUnit(connection, transaction), IZoneUnit
{
    private ZoneRows Zones => field ??= new(CreateCommand);

    public ZoneSettings? FindZoneSettings()
    {
        return Zones.FindSettings();
    }

    public void SaveZoneSettings(ZoneSettings settings)
    {
        Zones.SaveSettings(settings);
    }

    public IReadOnlyList<SessionZoneView> ReadZoneViews(Guid sessionId)
    {
        return Zones.ReadViews(StoredValue.ToText(sessionId));
    }

    public void AddZoneView(Guid sessionId, SessionZoneView view)
    {
        Zones.AddView(StoredValue.ToText(sessionId), view);
    }
}

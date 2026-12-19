using System;
using Kynex.Core.Training;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>
/// The lead-in, the end mode and the marker of timed sets inside one SQLite transaction. The session unit builds on it, as
/// it builds on the zone unit, so that the session unit does not couple to these types.
/// </summary>
/// <param name="connection">The open connection.</param>
/// <param name="transaction">The transaction of the unit.</param>
internal abstract class SqliteTimedSetUnit(SqliteConnection connection, SqliteTransaction transaction)
    : SqliteZoneUnit(connection, transaction), ITimedSetUnit
{
    private TimedSetRows TimedSets => field ??= new(CreateCommand);

    public TimeSpan? FindLeadIn()
    {
        return TimedSets.FindLeadIn();
    }

    public void SaveLeadIn(TimeSpan leadIn)
    {
        TimedSets.SaveLeadIn(leadIn);
    }

    public TimerAlertMode? FindTimerAlert()
    {
        return TimedSets.FindTimerAlert();
    }

    public void SaveTimerAlert(TimerAlertMode mode)
    {
        TimedSets.SaveTimerAlert(mode);
    }

    public bool FindExerciseOvertime(Guid exerciseId)
    {
        return TimedSets.FindOvertime(exerciseId);
    }

    public void SaveExerciseOvertime(Guid exerciseId, bool countsOn)
    {
        TimedSets.SaveOvertime(exerciseId, countsOn);
    }

    public TimedSetMarker? FindTimedSetMarker(Guid sessionId)
    {
        return TimedSets.FindMarker(sessionId);
    }

    public void SaveTimedSetMarker(TimedSetMarker marker)
    {
        TimedSets.SaveMarker(marker);
    }

    public void DeleteTimedSetMarker(Guid sessionId)
    {
        TimedSets.DeleteMarker(sessionId);
    }
}

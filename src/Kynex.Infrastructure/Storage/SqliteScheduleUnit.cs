using System;
using System.Collections.Generic;
using Kynex.Core.Schedule;
using Microsoft.Data.Sqlite;

namespace Kynex.Infrastructure.Storage;

/// <summary>
/// The weekly schedule inside one SQLite transaction. The session unit builds on it, so that each unit has one
/// transaction and the session unit does not couple to the schedule types.
/// </summary>
/// <param name="connection">The open connection.</param>
/// <param name="transaction">The transaction of the unit.</param>
internal abstract class SqliteScheduleUnit(SqliteConnection connection, SqliteTransaction transaction) : IScheduleUnit
{
    private ScheduleRows Schedule => field ??= new(CreateCommand);

    public WeeklySchedule ReadSchedule()
    {
        return Schedule.Read();
    }

    public void SaveSchedule(WeeklySchedule schedule)
    {
        Schedule.Save(schedule);
    }

    public IReadOnlyList<DateTimeOffset> ListCompletedStarts(DateTimeOffset since)
    {
        return Schedule.ListCompletedStarts(since);
    }

    public IReadOnlyList<ReminderDecision> ListDecisions(DateOnly since)
    {
        return Schedule.ListDecisions(since);
    }

    public void SaveDecision(ReminderDecision decision)
    {
        Schedule.SaveDecision(decision);
    }

    public void PruneDecisions(DateOnly before)
    {
        Schedule.PruneDecisions(before);
    }

    /// <summary>Creates a command in the transaction of the unit.</summary>
    /// <returns>The command. The caller disposes it.</returns>
    protected SqliteCommand CreateCommand()
    {
        SqliteCommand command = connection.CreateCommand();
        command.Transaction = transaction;
        return command;
    }
}

using System;
using System.Collections.Generic;

namespace Kynex.Core.Schedule;

/// <summary>The weekly schedule inside one store transaction.</summary>
public interface IScheduleUnit
{
    /// <summary>Reads the weekly schedule.</summary>
    /// <returns>The schedule. A store with no schedule gives an empty schedule with the reminders off.</returns>
    WeeklySchedule ReadSchedule();

    /// <summary>
    /// Writes the weekly schedule in this transaction. The stored schedule becomes equal to the given schedule: the save
    /// deletes each stored assignment and skip that the given schedule does not have. It changes no routine and no workout.
    /// </summary>
    /// <param name="schedule">The schedule.</param>
    void SaveSchedule(WeeklySchedule schedule);

    /// <summary>
    /// Reads when the completed workout sessions started. The schedule reads the history and never writes to it.
    /// </summary>
    /// <param name="since">The earliest start to give.</param>
    /// <returns>The first start of each completed session that started at or after the instant, the earliest first.</returns>
    IReadOnlyList<DateTimeOffset> ListCompletedStarts(DateTimeOffset since);

    /// <summary>Reads the stored decisions of the due reminders.</summary>
    /// <param name="since">The earliest date of an occurrence to give.</param>
    /// <returns>The decisions of the occurrences on this date or later.</returns>
    IReadOnlyList<ReminderDecision> ListDecisions(DateOnly since);

    /// <summary>
    /// Stores the decision of a due occurrence. The store keeps the first decision of an occurrence, so a second call
    /// for the same occurrence changes nothing.
    /// </summary>
    /// <param name="decision">The decision.</param>
    void SaveDecision(ReminderDecision decision);

    /// <summary>Deletes the decisions of the occurrences before a date. They cannot be due again.</summary>
    /// <param name="before">The first date to keep.</param>
    void PruneDecisions(DateOnly before);
}

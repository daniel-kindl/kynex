using System;
using System.Collections.Generic;

namespace Kynex.Core.Schedule;

/// <summary>What the planner reads from the store.</summary>
/// <param name="Schedule">The weekly schedule.</param>
/// <param name="RoutineNames">The current name of each planned routine. An assignment whose routine has no name has no reminder.</param>
/// <param name="Decided">The occurrences that already had their decision, so they get no second alert.</param>
/// <param name="CompletedStarts">When the completed workouts started, from three days before now.</param>
/// <param name="WorkoutOpen">True when a workout is active or paused.</param>
public sealed record ReminderInput(
    WeeklySchedule Schedule,
    IReadOnlyDictionary<Guid, string> RoutineNames,
    IReadOnlyCollection<OccurrenceKey> Decided,
    IReadOnlyList<DateTimeOffset> CompletedStarts,
    bool WorkoutOpen);

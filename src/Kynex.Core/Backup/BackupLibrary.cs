using System.Collections.Generic;
using Kynex.Core.HeartRate;
using Kynex.Core.Schedule;
using Kynex.Core.Training;

namespace Kynex.Core.Backup;

/// <summary>The records of a backup file apart from the workouts.</summary>
/// <param name="CustomExercises">The custom exercises, also the archived ones.</param>
/// <param name="Routines">The routines with their strength and cardio activities.</param>
/// <param name="Schedule">The weekly schedule with its skips and the reminder switch.</param>
/// <param name="Settings">The settings of the user.</param>
/// <param name="Sensors">The heart rate sensors that the ledgers name.</param>
/// <param name="Tombstones">The tombstones of the deleted workouts.</param>
public sealed record BackupLibrary(
    IReadOnlyList<ExerciseDefinition> CustomExercises,
    IReadOnlyList<Routine> Routines,
    WeeklySchedule Schedule,
    BackupSettings Settings,
    IReadOnlyList<HeartRateSensor> Sensors,
    IReadOnlyList<WorkoutTombstone> Tombstones);

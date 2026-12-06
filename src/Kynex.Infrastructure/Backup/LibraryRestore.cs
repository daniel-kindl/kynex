using System;
using System.Collections.Generic;
using Kynex.Core.Backup;
using Kynex.Core.Schedule;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;

namespace Kynex.Infrastructure.Backup;

/// <summary>Writes the custom exercises, the routines, the schedule and the settings of a restore into the staging copy.</summary>
/// <param name="unit">The unit on the staging copy.</param>
/// <param name="rows">The restore SQL on the staging copy.</param>
/// <param name="steps">The writes of the plan by record.</param>
/// <param name="expected">The expectation that the writes add to.</param>
internal sealed class LibraryRestore(SqliteSessionUnit unit, RestoreRows rows, IReadOnlyDictionary<RecordKey, RestoreStep> steps, RestoreExpectation expected)
{
    private static readonly RecordKey SettingsKey = new(RestoreKind.Settings, Guid.Empty);
    private static readonly RecordKey ScheduleKey = new(RestoreKind.Schedule, Guid.Empty);

    /// <summary>Writes the library. The schedule comes before the removal of a routine, because an assignment refers to its routine.</summary>
    /// <param name="library">The library of the file.</param>
    public void Apply(BackupLibrary library)
    {
        foreach (ExerciseDefinition exercise in library.CustomExercises)
        {
            WriteExercise(exercise, Find(RestoreKind.Exercise, exercise.Id));
        }

        foreach (Routine routine in library.Routines)
        {
            WriteRoutine(routine, Find(RestoreKind.Routine, routine.Id));
        }

        if (steps.TryGetValue(ScheduleKey, out RestoreStep? schedule))
        {
            WeeklySchedule written = schedule.Kind == RestoreStepKind.Delete ? WeeklySchedule.Create() : library.Schedule;
            unit.SaveSchedule(written);
            expected.ScheduleWritten = true;
            expected.Schedule = BackupDigests.Schedule(written);
        }

        foreach (RestoreStep step in steps.Values)
        {
            Remove(step);
        }

        if (steps.TryGetValue(SettingsKey, out RestoreStep? settings))
        {
            BackupSettings written = settings.Kind == RestoreStepKind.Delete ? BackupSettings.Empty : library.Settings;
            WriteSettings(written);
            expected.SettingsWritten = true;
            expected.Settings = BackupDigests.Settings(written);
        }
    }

    private RestoreStepKind? Find(RestoreKind kind, Guid id)
    {
        return steps.TryGetValue(new RecordKey(kind, id), out RestoreStep? step) ? step.Kind : null;
    }

    private void WriteExercise(ExerciseDefinition exercise, RestoreStepKind? step)
    {
        ExerciseDefinition? written = step switch
        {
            RestoreStepKind.Insert or RestoreStepKind.Overwrite => exercise,
            RestoreStepKind.InsertCopy => exercise with { Id = Guid.NewGuid() },
            RestoreStepKind.Delete or RestoreStepKind.MoveThenDelete or RestoreStepKind.InsertTombstone or null => null,
            _ => throw new ArgumentOutOfRangeException(nameof(step), step, "The step is not defined."),
        };
        if (written is not null)
        {
            unit.SaveCustomExercise(written);
            expected.Exercises[written.Id] = BackupDigests.Exercise(written).Content;
        }
    }

    private void WriteRoutine(Routine routine, RestoreStepKind? step)
    {
        Routine? written = step switch
        {
            RestoreStepKind.Insert or RestoreStepKind.Overwrite => routine,
            RestoreStepKind.InsertCopy => WorkoutCopies.Copy(routine),
            RestoreStepKind.Delete or RestoreStepKind.MoveThenDelete or RestoreStepKind.InsertTombstone or null => null,
            _ => throw new ArgumentOutOfRangeException(nameof(step), step, "The step is not defined."),
        };
        if (written is not null)
        {
            unit.SaveRoutine(written);
            expected.Routines[written.Id] = BackupDigests.Routine(written).Content;
        }
    }

    private void Remove(RestoreStep step)
    {
        if (step.Kind != RestoreStepKind.Delete)
        {
            return;
        }

        if (step.Key.Kind == RestoreKind.Routine)
        {
            unit.DeleteRoutine(step.Key.Id);
            _ = expected.RemovedRoutines.Add(step.Key.Id);
        }
        else if (step.Key.Kind == RestoreKind.Exercise)
        {
            rows.DeleteCustomExercise(step.Key.Id);
            _ = expected.RemovedExercises.Add(step.Key.Id);
        }
    }

    private void WriteSettings(BackupSettings settings)
    {
        if (settings.Units is { } units)
        {
            unit.SaveDisplayUnits(units);
        }
        else
        {
            rows.DeleteDisplayUnits();
        }

        if (settings.GlobalRest is { } rest)
        {
            unit.SaveGlobalRest(rest);
        }
        else
        {
            rows.DeleteGlobalRest();
        }

        if (settings.Zones is { } zones)
        {
            unit.SaveZoneSettings(zones);
        }
        else
        {
            rows.DeleteZoneSettings();
        }

        rows.DeleteExerciseRests();
        foreach (KeyValuePair<Guid, TimeSpan> exerciseRest in settings.ExerciseRests)
        {
            unit.SaveExerciseRest(exerciseRest.Key, exerciseRest.Value);
        }

        rows.DeleteFavorites();
        foreach (Guid favorite in settings.Favorites)
        {
            unit.SetFavorite(favorite, isFavorite: true);
        }
    }
}

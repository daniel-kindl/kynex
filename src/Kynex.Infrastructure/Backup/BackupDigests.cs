using System;
using Kynex.Core.Backup;
using Kynex.Core.Schedule;
using Kynex.Core.Training;

namespace Kynex.Infrastructure.Backup;

/// <summary>
/// Gives the content checksum of each record that a restore compares. The checksum comes from the canonical JSON of the
/// backup format, so the backup file and the phone give the same checksum for the same content.
/// </summary>
internal static class BackupDigests
{
    /// <summary>Gives the digest of a completed workout. The content leaves out the revision.</summary>
    /// <param name="workout">The workout.</param>
    /// <returns>The digest.</returns>
    public static WorkoutDigest Workout(BackupWorkout workout)
    {
        string content = BackupFormat.Hash(writer => WorkoutJson.WriteWorkout(writer, workout, withRevision: false));
        WorkoutSession session = workout.Session;
        return new WorkoutDigest(session.Id, session.Revision, content, session.StartedAt ?? DateTimeOffset.UnixEpoch);
    }

    /// <summary>Gives the digest of a routine.</summary>
    /// <param name="routine">The routine.</param>
    /// <returns>The digest.</returns>
    public static RecordDigest Routine(Routine routine)
    {
        return new RecordDigest(routine.Id, routine.Name, BackupFormat.Hash(writer => LibraryJson.WriteRoutine(writer, routine)));
    }

    /// <summary>Gives the digest of a custom exercise.</summary>
    /// <param name="exercise">The exercise.</param>
    /// <returns>The digest.</returns>
    public static RecordDigest Exercise(ExerciseDefinition exercise)
    {
        return new RecordDigest(exercise.Id, exercise.Name, BackupFormat.Hash(writer => LibraryJson.WriteExercise(writer, exercise)));
    }

    /// <summary>Gives the checksum of the settings.</summary>
    /// <param name="settings">The settings.</param>
    /// <returns>The SHA-256, or null when the user set no setting.</returns>
    public static string? Settings(BackupSettings settings)
    {
        bool empty = settings is { Units: null, GlobalRest: null, Zones: null, ExerciseRests.Count: 0, Favorites.Count: 0 };
        return empty ? null : BackupFormat.Hash(writer => SettingsJson.WriteSettings(writer, settings));
    }

    /// <summary>Gives the checksum of the weekly schedule.</summary>
    /// <param name="schedule">The schedule.</param>
    /// <returns>The SHA-256, or null when the schedule has no assignment and no skip.</returns>
    public static string? Schedule(WeeklySchedule schedule)
    {
        bool empty = schedule.Assignments.Count == 0 && schedule.Skips.Count == 0;
        return empty ? null : BackupFormat.Hash(writer => SettingsJson.WriteSchedule(writer, schedule));
    }
}

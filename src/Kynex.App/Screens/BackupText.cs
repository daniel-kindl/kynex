using System;
using Kynex.App.Formatting;
using Kynex.App.Text;
using Kynex.Core.Backup;

namespace Kynex.App.Screens;

/// <summary>The text of the backup screen for each failure category, each preview count and each conflict.</summary>
internal static class BackupText
{
    /// <summary>Gives the text of a failure, with what the user can do.</summary>
    /// <param name="formatter">The formatter.</param>
    /// <param name="failure">The failure category.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value is not defined.</exception>
    public static string Failure(ValueFormatter formatter, BackupFailure failure)
    {
        string key = failure switch
        {
            BackupFailure.NotABackup => TextKey.BACKUP_NOT_A_BACKUP,
            BackupFailure.WrongPassword => TextKey.BACKUP_WRONG_PASSWORD,
            BackupFailure.Damaged => TextKey.BACKUP_DAMAGED,
            BackupFailure.TooLarge => TextKey.BACKUP_TOO_LARGE,
            BackupFailure.NewerVersion => TextKey.BACKUP_NEWER_VERSION,
            BackupFailure.InvalidContent => TextKey.BACKUP_INVALID_CONTENT,
            BackupFailure.WorkoutOpen => TextKey.BACKUP_WORKOUT_OPEN,
            BackupFailure.Changed => TextKey.BACKUP_CHANGED,
            BackupFailure.StorageFull => TextKey.BACKUP_STORAGE_FULL,
            BackupFailure.StoreFailed or BackupFailure.None => TextKey.BACKUP_STORE_FAILED,
            _ => throw new ArgumentOutOfRangeException(nameof(failure), failure, message: null),
        };
        return formatter.Format(key);
    }

    /// <summary>Gives the change of one named record, in the singular.</summary>
    /// <param name="formatter">The formatter.</param>
    /// <param name="action">The action of the record: add, delete, replace or remove.</param>
    /// <returns>The text.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The preview does not name a record with this action.</exception>
    public static string Named(ValueFormatter formatter, RestoreAction action)
    {
        string key = action switch
        {
            RestoreAction.Add => TextKey.RESTORE_NAMED_ADD,
            RestoreAction.DeleteLocal => TextKey.RESTORE_NAMED_DELETE_LOCAL,
            RestoreAction.ReplaceLocal => TextKey.RESTORE_NAMED_REPLACE_LOCAL,
            RestoreAction.RemoveLocal => TextKey.RESTORE_NAMED_REMOVE_LOCAL,
            RestoreAction.Identical or RestoreAction.Conflict or RestoreAction.DeletedOnPhone or RestoreAction.AddTombstone
                => throw new ArgumentOutOfRangeException(nameof(action), action, message: null),
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, message: null),
        };
        return formatter.Format(key);
    }

    /// <summary>Gives the preview label of an action.</summary>
    /// <param name="formatter">The formatter.</param>
    /// <param name="action">The action.</param>
    /// <returns>The label.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value is not defined.</exception>
    public static string Count(ValueFormatter formatter, RestoreAction action)
    {
        string key = action switch
        {
            RestoreAction.Add => TextKey.RESTORE_COUNT_ADD,
            RestoreAction.Identical => TextKey.RESTORE_COUNT_IDENTICAL,
            RestoreAction.Conflict => TextKey.RESTORE_COUNT_CONFLICT,
            RestoreAction.DeletedOnPhone => TextKey.RESTORE_COUNT_DELETED_ON_PHONE,
            RestoreAction.DeleteLocal => TextKey.RESTORE_COUNT_DELETE_LOCAL,
            RestoreAction.ReplaceLocal => TextKey.RESTORE_COUNT_REPLACE_LOCAL,
            RestoreAction.RemoveLocal => TextKey.RESTORE_COUNT_REMOVE_LOCAL,
            RestoreAction.AddTombstone => TextKey.RESTORE_COUNT_ADD_TOMBSTONE,
            _ => throw new ArgumentOutOfRangeException(nameof(action), action, message: null),
        };
        return formatter.Format(key);
    }

    /// <summary>Gives the title of an item with two versions.</summary>
    /// <param name="formatter">The formatter.</param>
    /// <param name="item">The item.</param>
    /// <param name="zone">The time zone of the phone.</param>
    /// <returns>The title.</returns>
    /// <exception cref="ArgumentOutOfRangeException">The value is not defined.</exception>
    public static string Title(ValueFormatter formatter, RestoreItem item, TimeZoneInfo zone)
    {
        return item.Key.Kind switch
        {
            RestoreKind.Workout => formatter.Format(TextKey.CONFLICT_WORKOUT, Started(formatter, item, zone)),
            RestoreKind.Routine => formatter.Format(TextKey.CONFLICT_ROUTINE, item.Name ?? string.Empty),
            RestoreKind.Exercise => formatter.Format(TextKey.CONFLICT_EXERCISE, item.Name ?? string.Empty),
            RestoreKind.Settings => formatter.Format(TextKey.CONFLICT_SETTINGS),
            RestoreKind.Schedule => formatter.Format(TextKey.CONFLICT_SCHEDULE),
            _ => throw new ArgumentOutOfRangeException(nameof(item), item.Key.Kind, message: null),
        };
    }

    private static string Started(ValueFormatter formatter, RestoreItem item, TimeZoneInfo zone)
    {
        return item.StartedAt is { } started
            ? formatter.Date(started, zone) + " " + formatter.TimeOfDay(started, zone)
            : formatter.Format(TextKey.VALUE_ABSENT);
    }
}

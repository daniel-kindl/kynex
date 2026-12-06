using System;

namespace Kynex.Core.Backup;

/// <summary>One record in the preview of a restore.</summary>
/// <param name="Key">The record.</param>
/// <param name="Action">What the restore does.</param>
/// <param name="Name">The name of a routine or an exercise, or null.</param>
/// <param name="StartedAt">The start of a workout, or null.</param>
public sealed record RestoreItem(RecordKey Key, RestoreAction Action, string? Name, DateTimeOffset? StartedAt)
{
    /// <summary>Gets a value indicating whether the file deleted the workout that the phone changed.</summary>
    public bool BackupDeletes { get; init; }
}

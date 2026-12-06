namespace Kynex.Core.Backup;

/// <summary>The result of a backup command: a value, or the category of the failure.</summary>
/// <typeparam name="T">The type of the value.</typeparam>
/// <param name="Value">The value, or null when the command failed.</param>
/// <param name="Failure">The category of the failure, or <see cref="BackupFailure.None"/>.</param>
public sealed record BackupResult<T>(T? Value, BackupFailure Failure)
    where T : class
{
    /// <summary>Gets a value indicating whether the command succeeded.</summary>
    public bool Succeeded => Failure == BackupFailure.None && Value is not null;
}

using System;
using System.Globalization;

namespace Kynex.Infrastructure.Storage;

/// <summary>
/// The workout store could not move its schema to the current version.
/// The store keeps the schema version and the data that it had before the open.
/// </summary>
public sealed class StoreMigrationException : Exception
{
    /// <summary>Gets the value of <see cref="FromVersion"/> when the store could not read its schema version.</summary>
    public static long UnknownVersion => -1;

    /// <summary>Creates the exception.</summary>
    public StoreMigrationException()
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message.</param>
    public StoreMigrationException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public StoreMigrationException(string message, Exception innerException)
        : base(message, innerException)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="fromVersion">The schema version that the store keeps.</param>
    /// <param name="targetVersion">The schema version that the open could not reach.</param>
    /// <param name="innerException">The cause, or null.</param>
    internal StoreMigrationException(long fromVersion, long targetVersion, Exception? innerException)
        : this(fromVersion, targetVersion, StoreMigrationFailure.StepFailed, innerException)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="fromVersion">The schema version that the store keeps.</param>
    /// <param name="targetVersion">The schema version that the open could not reach.</param>
    /// <param name="reason">Why the open failed.</param>
    /// <param name="innerException">The cause, or null.</param>
    internal StoreMigrationException(long fromVersion, long targetVersion, StoreMigrationFailure reason, Exception? innerException)
        : base(
            string.Create(CultureInfo.InvariantCulture, $"The workout store could not migrate from schema version {fromVersion} to {targetVersion}."),
            innerException)
    {
        FromVersion = fromVersion;
        TargetVersion = targetVersion;
        Reason = reason;
    }

    /// <summary>Gets why the open failed.</summary>
    public StoreMigrationFailure Reason { get; }

    /// <summary>Gets the schema version that the store keeps, or <see cref="UnknownVersion"/> when the store could not read it.</summary>
    public long FromVersion { get; }

    /// <summary>Gets the schema version that the open could not reach.</summary>
    public long TargetVersion { get; }
}

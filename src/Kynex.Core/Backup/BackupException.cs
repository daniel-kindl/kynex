using System;

namespace Kynex.Core.Backup;

/// <summary>
/// A backup or a restore did not complete. The message names the failed check, never a file name, a password or a value
/// of a record. The local data did not change.
/// </summary>
public sealed class BackupException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="BackupException"/> class.</summary>
    public BackupException()
    {
        Failure = BackupFailure.StoreFailed;
    }

    /// <summary>Initializes a new instance of the <see cref="BackupException"/> class.</summary>
    /// <param name="message">The failed check.</param>
    public BackupException(string message)
        : base(message)
    {
        Failure = BackupFailure.StoreFailed;
    }

    /// <summary>Initializes a new instance of the <see cref="BackupException"/> class.</summary>
    /// <param name="message">The failed check.</param>
    /// <param name="innerException">The cause.</param>
    public BackupException(string message, Exception innerException)
        : base(message, innerException)
    {
        Failure = BackupFailure.StoreFailed;
    }

    /// <summary>Initializes a new instance of the <see cref="BackupException"/> class.</summary>
    /// <param name="failure">The failure category.</param>
    /// <param name="message">The failed check.</param>
    public BackupException(BackupFailure failure, string message)
        : base(message)
    {
        Failure = failure;
    }

    /// <summary>Initializes a new instance of the <see cref="BackupException"/> class.</summary>
    /// <param name="failure">The failure category.</param>
    /// <param name="message">The failed check.</param>
    /// <param name="innerException">The cause.</param>
    public BackupException(BackupFailure failure, string message, Exception innerException)
        : base(message, innerException)
    {
        Failure = failure;
    }

    /// <summary>Gets the failure category.</summary>
    public BackupFailure Failure { get; }
}

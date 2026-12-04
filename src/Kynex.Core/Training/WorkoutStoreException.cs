using System;

namespace Kynex.Core.Training;

/// <summary>The workout store could not complete an operation. The store reported the failure.</summary>
public sealed class WorkoutStoreException : Exception
{
    /// <summary>Creates the exception.</summary>
    public WorkoutStoreException()
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message.</param>
    public WorkoutStoreException(string message)
        : base(message)
    {
    }

    /// <summary>Creates the exception.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public WorkoutStoreException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

using System;

namespace Kynex.Core.Updates;

/// <summary>The update state store could not read or write.</summary>
public sealed class UpdateStateException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="UpdateStateException"/> class.</summary>
    public UpdateStateException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="UpdateStateException"/> class.</summary>
    /// <param name="message">The message.</param>
    public UpdateStateException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="UpdateStateException"/> class.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public UpdateStateException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

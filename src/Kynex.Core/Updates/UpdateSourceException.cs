using System;

namespace Kynex.Core.Updates;

/// <summary>GitHub could not be reached, or its answer could not be read.</summary>
public sealed class UpdateSourceException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="UpdateSourceException"/> class.</summary>
    public UpdateSourceException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="UpdateSourceException"/> class.</summary>
    /// <param name="message">The message.</param>
    public UpdateSourceException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="UpdateSourceException"/> class.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public UpdateSourceException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

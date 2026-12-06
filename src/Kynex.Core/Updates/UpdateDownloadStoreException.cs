using System;

namespace Kynex.Core.Updates;

/// <summary>The update download store could not read or write.</summary>
public sealed class UpdateDownloadStoreException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="UpdateDownloadStoreException"/> class.</summary>
    public UpdateDownloadStoreException()
    {
    }

    /// <summary>Initializes a new instance of the <see cref="UpdateDownloadStoreException"/> class.</summary>
    /// <param name="message">The message.</param>
    public UpdateDownloadStoreException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="UpdateDownloadStoreException"/> class.</summary>
    /// <param name="message">The message.</param>
    /// <param name="innerException">The cause.</param>
    public UpdateDownloadStoreException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

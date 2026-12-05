using System;

namespace Kynex.Core.Updates;

/// <summary>The result of reading signed update metadata: the value, or the reason for the rejection.</summary>
/// <typeparam name="T">The type of the metadata.</typeparam>
public sealed class MetadataResult<T>
    where T : class
{
    internal MetadataResult(T? value, ReleaseRejection? rejection)
    {
        Value = value;
        Rejection = rejection;
    }

    /// <summary>Gets the trusted metadata, or null when it was rejected.</summary>
    public T? Value { get; }

    /// <summary>Gets the reason for the rejection, or null when the metadata is trusted.</summary>
    public ReleaseRejection? Rejection { get; }
}

/// <summary>Makes metadata results.</summary>
public static class MetadataResult
{
    /// <summary>Makes a result for trusted metadata.</summary>
    /// <typeparam name="T">The type of the metadata.</typeparam>
    /// <param name="value">The metadata.</param>
    /// <returns>The result.</returns>
    public static MetadataResult<T> Trusted<T>(T value)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(value);
        return new MetadataResult<T>(value, rejection: null);
    }

    /// <summary>Makes a result for rejected metadata.</summary>
    /// <typeparam name="T">The type of the metadata.</typeparam>
    /// <param name="rejection">The reason.</param>
    /// <returns>The result.</returns>
    public static MetadataResult<T> Rejected<T>(ReleaseRejection rejection)
        where T : class
    {
        return new MetadataResult<T>(value: null, rejection);
    }
}

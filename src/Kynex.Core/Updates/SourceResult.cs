using System;

namespace Kynex.Core.Updates;

/// <summary>The result of a request of the release source.</summary>
/// <typeparam name="T">The type of the data.</typeparam>
public sealed class SourceResult<T>
    where T : class
{
    internal SourceResult(SourceStatus status, T? value, string? entityTag, RetryCategory failure, TimeSpan? retryAfter)
    {
        Status = status;
        Value = value;
        EntityTag = entityTag;
        Failure = failure;
        RetryAfter = retryAfter;
    }

    /// <summary>Gets the status.</summary>
    public SourceStatus Status { get; }

    /// <summary>Gets the data, or null.</summary>
    public T? Value { get; }

    /// <summary>Gets the entity tag of the response, or null.</summary>
    public string? EntityTag { get; }

    /// <summary>Gets why the request failed, or <see cref="RetryCategory.None"/>.</summary>
    public RetryCategory Failure { get; }

    /// <summary>Gets how long GitHub asked Kynex to wait, or null.</summary>
    public TimeSpan? RetryAfter { get; }
}

/// <summary>Makes results of the release source.</summary>
public static class SourceResult
{
    /// <summary>Makes a result with new data.</summary>
    /// <typeparam name="T">The type of the data.</typeparam>
    /// <param name="value">The data.</param>
    /// <param name="entityTag">The entity tag, or null.</param>
    /// <returns>The result.</returns>
    public static SourceResult<T> Fetched<T>(T value, string? entityTag = null)
        where T : class
    {
        ArgumentNullException.ThrowIfNull(value);
        return new SourceResult<T>(SourceStatus.Fetched, value, entityTag, RetryCategory.None, retryAfter: null);
    }

    /// <summary>Makes a "not modified" result.</summary>
    /// <typeparam name="T">The type of the data.</typeparam>
    /// <param name="value">The cached data, or null when the caller keeps it.</param>
    /// <returns>The result.</returns>
    public static SourceResult<T> NotModified<T>(T? value = null)
        where T : class
    {
        return new SourceResult<T>(SourceStatus.NotModified, value, entityTag: null, RetryCategory.None, retryAfter: null);
    }

    /// <summary>Makes a "not found" result.</summary>
    /// <typeparam name="T">The type of the data.</typeparam>
    /// <returns>The result.</returns>
    public static SourceResult<T> NotFound<T>()
        where T : class
    {
        return new SourceResult<T>(SourceStatus.NotFound, value: null, entityTag: null, RetryCategory.None, retryAfter: null);
    }

    /// <summary>Makes a failed result.</summary>
    /// <typeparam name="T">The type of the data.</typeparam>
    /// <param name="failure">Why the request failed.</param>
    /// <param name="retryAfter">How long GitHub asked Kynex to wait, or null.</param>
    /// <returns>The result.</returns>
    public static SourceResult<T> Failed<T>(RetryCategory failure, TimeSpan? retryAfter = null)
        where T : class
    {
        return new SourceResult<T>(SourceStatus.Failed, value: null, entityTag: null, failure, retryAfter);
    }
}

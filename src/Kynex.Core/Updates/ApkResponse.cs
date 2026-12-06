using System;
using System.IO;
using System.Threading.Tasks;

namespace Kynex.Core.Updates;

/// <summary>
/// The response to an APK request. Its body throws an <see cref="IOException"/> when the network fails or stops sending,
/// and an <see cref="OperationCanceledException"/> only for a cancellation.
/// </summary>
public sealed class ApkResponse : IAsyncDisposable
{
    private readonly IDisposable? _owner;

    private ApkResponse(ApkResponseStatus status, Stream? body, ApkHeaders headers, IDisposable? owner, RetryCategory failure, TimeSpan? retryAfter)
    {
        Status = status;
        Body = body;
        Headers = headers;
        _owner = owner;
        Failure = failure;
        RetryAfter = retryAfter;
    }

    /// <summary>Gets the status.</summary>
    public ApkResponseStatus Status { get; }

    /// <summary>Gets the body of a full or partial response, or null.</summary>
    public Stream? Body { get; }

    /// <summary>Gets the headers that the download checks.</summary>
    public ApkHeaders Headers { get; }

    /// <summary>Gets why the request failed, or <see cref="RetryCategory.None"/>.</summary>
    public RetryCategory Failure { get; }

    /// <summary>Gets how long the server asked Kynex to wait, or null.</summary>
    public TimeSpan? RetryAfter { get; }

    /// <summary>Makes a response with a body.</summary>
    /// <param name="status">Full or partial.</param>
    /// <param name="body">The body.</param>
    /// <param name="headers">The headers.</param>
    /// <param name="owner">What to dispose after the body, for example the HTTP response, or null.</param>
    /// <returns>The response.</returns>
    /// <exception cref="ArgumentException">The status has no body.</exception>
    public static ApkResponse WithBody(ApkResponseStatus status, Stream body, ApkHeaders headers, IDisposable? owner = null)
    {
        ArgumentNullException.ThrowIfNull(body);
        ArgumentNullException.ThrowIfNull(headers);
        return status is ApkResponseStatus.Full or ApkResponseStatus.Partial
            ? new ApkResponse(status, body, headers, owner, RetryCategory.None, retryAfter: null)
            : throw new ArgumentException("Only a full or partial response has a body.", nameof(status));
    }

    /// <summary>Makes a response that tells that the server refused the range.</summary>
    /// <returns>The response.</returns>
    public static ApkResponse RangeNotSatisfiable()
    {
        return new ApkResponse(ApkResponseStatus.RangeNotSatisfiable, body: null, ApkHeaders.None, owner: null, RetryCategory.None, retryAfter: null);
    }

    /// <summary>Makes a failed response.</summary>
    /// <param name="failure">Why the request failed. None becomes an invalid response.</param>
    /// <param name="retryAfter">How long the server asked Kynex to wait, or null.</param>
    /// <returns>The response.</returns>
    public static ApkResponse Failed(RetryCategory failure, TimeSpan? retryAfter = null)
    {
        RetryCategory category = failure == RetryCategory.None ? RetryCategory.InvalidResponse : failure;
        return new ApkResponse(ApkResponseStatus.Failed, body: null, ApkHeaders.None, owner: null, category, retryAfter);
    }

    /// <inheritdoc/>
    public async ValueTask DisposeAsync()
    {
        if (Body is not null)
        {
            await Body.DisposeAsync().ConfigureAwait(false);
        }

        _owner?.Dispose();
    }
}

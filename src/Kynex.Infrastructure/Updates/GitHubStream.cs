using System;
using System.Net.Http;
using Kynex.Core.Updates;

namespace Kynex.Infrastructure.Updates;

/// <summary>The result of a streaming GitHub request: the response with its headers, or the failure.</summary>
/// <param name="Response">The response that is not a redirect, or null after a failure. The caller disposes it.</param>
/// <param name="Failure">Why the request failed, or <see cref="RetryCategory.None"/>.</param>
/// <param name="RetryAfter">How long the server asked Kynex to wait, or null.</param>
internal sealed record GitHubStream(HttpResponseMessage? Response, RetryCategory Failure, TimeSpan? RetryAfter)
{
    /// <summary>Makes a failed result.</summary>
    /// <param name="failure">Why the request failed.</param>
    /// <returns>The result.</returns>
    public static GitHubStream Failed(RetryCategory failure)
    {
        return new GitHubStream(Response: null, failure, RetryAfter: null);
    }
}

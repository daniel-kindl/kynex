using System;
using Kynex.Core.Updates;

namespace Kynex.Infrastructure.Updates;

/// <summary>The result of one GET request to GitHub, after the redirects.</summary>
/// <param name="Status">The status.</param>
/// <param name="Body">The body of a fetched response.</param>
/// <param name="EntityTag">The ETag of the response, or null.</param>
/// <param name="Failure">Why the request failed, or none.</param>
/// <param name="RetryAfter">How long GitHub asked Kynex to wait, or null.</param>
/// <param name="Next">The next page from the Link header, or null.</param>
internal sealed record GitHubResponse(SourceStatus Status, byte[]? Body, string? EntityTag, RetryCategory Failure, TimeSpan? RetryAfter, Uri? Next)
{
    /// <summary>Makes a failed result.</summary>
    /// <param name="failure">Why the request failed.</param>
    /// <param name="retryAfter">How long GitHub asked Kynex to wait, or null.</param>
    /// <returns>The result.</returns>
    public static GitHubResponse Failed(RetryCategory failure, TimeSpan? retryAfter)
    {
        return new GitHubResponse(SourceStatus.Failed, Body: null, EntityTag: null, failure, retryAfter, Next: null);
    }
}

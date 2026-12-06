using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Infrastructure.Updates;

/// <summary>
/// Sends unauthenticated GET requests to GitHub. It sends no credentials and no cookie. It follows a redirect only to an
/// allowed GitHub host over HTTPS, at most five times, and refuses a body above the size limit. A failure becomes a
/// retry category; only the cancellation of the caller throws.
/// </summary>
/// <param name="handler">The HTTP handler. It must not follow redirects. The caller keeps the ownership.</param>
/// <param name="time">The clock, for the request timeout and the reset of a rate limit.</param>
internal sealed class GitHubHttp(HttpMessageHandler handler, TimeProvider time) : IDisposable
{
    /// <summary>The host of the REST API.</summary>
    public const string API_HOST = "api.github.com";

    private const string API_VERSION = "2022-11-28";
    private const string USER_AGENT = "Kynex-Updater";
    private const int MAX_REDIRECTS = 5;
    private const int BUFFER_BYTES = 16 * 1024;
    private const long LAST_UNIX_SECOND = 253_402_300_799;

    private static readonly TimeSpan RequestTimeout = TimeSpan.FromSeconds(30);
    private static readonly string[] AllowedHosts = [API_HOST, "github.com", "release-assets.githubusercontent.com", "objects.githubusercontent.com"];

    private readonly HttpClient _client = new(handler, disposeHandler: false) { Timeout = Timeout.InfiniteTimeSpan };

    /// <summary>Returns true for an HTTPS address on an allowed GitHub host, on the default port and with no user information.</summary>
    /// <param name="uri">The address.</param>
    /// <returns>True when Kynex can send a request to it.</returns>
    public static bool IsAllowed(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        return uri.IsAbsoluteUri
            && string.Equals(uri.Scheme, Uri.UriSchemeHttps, StringComparison.Ordinal)
            && uri.IsDefaultPort
            && uri.UserInfo.Length == 0
            && Array.Exists(AllowedHosts, host => string.Equals(host, uri.IdnHost, StringComparison.OrdinalIgnoreCase));
    }

    /// <summary>Sends a GET request and follows the allowed redirects.</summary>
    /// <param name="uri">The address.</param>
    /// <param name="accept">The media type to accept.</param>
    /// <param name="entityTag">The stored ETag for a conditional request, or null.</param>
    /// <param name="maxBytes">The largest body to accept.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The result.</returns>
    public async Task<GitHubResponse> GetAsync(Uri uri, string accept, string? entityTag, int maxBytes, CancellationToken cancellationToken)
    {
        using CancellationTokenSource timeout = new(RequestTimeout, time);
        using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            Uri current = uri;
            for (int hop = 0; ; hop++)
            {
                if (!IsAllowed(current))
                {
                    return GitHubResponse.Failed(RetryCategory.InvalidResponse, retryAfter: null);
                }

                using HttpRequestMessage request = CreateRequest(current, accept, hop == 0 ? entityTag : null);
                using HttpResponseMessage response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token).ConfigureAwait(false);
                if (!IsRedirect(response.StatusCode))
                {
                    return await ReadAsync(response, maxBytes, linked.Token).ConfigureAwait(false);
                }

                if (hop == MAX_REDIRECTS || response.Headers.Location is not { } location)
                {
                    return GitHubResponse.Failed(RetryCategory.InvalidResponse, retryAfter: null);
                }

                current = location.IsAbsoluteUri ? location : new Uri(current, location);
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return GitHubResponse.Failed(RetryCategory.Offline, retryAfter: null);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            return GitHubResponse.Failed(RetryCategory.Offline, retryAfter: null);
        }
    }

    /// <summary>
    /// Sends a GET request for a large body and follows the allowed redirects. It adds the same headers on each hop. The
    /// timeout covers only the headers, so that the caller can read a body for longer.
    /// </summary>
    /// <param name="uri">The address.</param>
    /// <param name="accept">The media type to accept.</param>
    /// <param name="addHeaders">Adds headers to each request.</param>
    /// <param name="cancellationToken">Cancels the request.</param>
    /// <returns>The response that is not a redirect, or a failure. The caller disposes the response.</returns>
    public async Task<GitHubStream> OpenAsync(Uri uri, string accept, Action<HttpRequestHeaders> addHeaders, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(addHeaders);
        using CancellationTokenSource timeout = new(RequestTimeout, time);
        using CancellationTokenSource linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            Uri current = uri;
            for (int hop = 0; ; hop++)
            {
                if (!IsAllowed(current))
                {
                    return GitHubStream.Failed(RetryCategory.InvalidResponse);
                }

                using HttpRequestMessage request = CreateRequest(current, accept, entityTag: null);
                addHeaders(request.Headers);
                HttpResponseMessage response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, linked.Token).ConfigureAwait(false);
                if (!IsRedirect(response.StatusCode))
                {
                    return new GitHubStream(response, RetryCategory.None, RetryWait(response));
                }

                using (response)
                {
                    if (hop == MAX_REDIRECTS || response.Headers.Location is not { } location)
                    {
                        return GitHubStream.Failed(RetryCategory.InvalidResponse);
                    }

                    current = location.IsAbsoluteUri ? location : new Uri(current, location);
                }
            }
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return GitHubStream.Failed(RetryCategory.Offline);
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException)
        {
            return GitHubStream.Failed(RetryCategory.Offline);
        }
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _client.Dispose();
    }

    private static HttpRequestMessage CreateRequest(Uri uri, string accept, string? entityTag)
    {
        HttpRequestMessage request = new(HttpMethod.Get, uri);
        request.Headers.UserAgent.Add(new ProductInfoHeaderValue(USER_AGENT, "1"));
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue(accept));
        if (string.Equals(uri.IdnHost, API_HOST, StringComparison.OrdinalIgnoreCase))
        {
            request.Headers.Add("X-GitHub-Api-Version", API_VERSION);
        }

        if (entityTag is not null)
        {
            _ = request.Headers.TryAddWithoutValidation("If-None-Match", entityTag);
        }

        return request;
    }

    private static bool IsRedirect(HttpStatusCode status)
    {
        return status is HttpStatusCode.MovedPermanently or HttpStatusCode.Found or HttpStatusCode.SeeOther
            or HttpStatusCode.TemporaryRedirect or HttpStatusCode.PermanentRedirect;
    }

    private static Uri? NextPage(HttpResponseMessage response)
    {
        if (!response.Headers.TryGetValues("Link", out IEnumerable<string>? values))
        {
            return null;
        }

        foreach (string value in values)
        {
            foreach (string link in value.Split(','))
            {
                string[] parts = link.Split(';', StringSplitOptions.TrimEntries);
                if (Array.Exists(parts, part => string.Equals(part, "rel=\"next\"", StringComparison.Ordinal)))
                {
                    return parts[0] is ['<', .. string target, '>'] && Uri.TryCreate(target, UriKind.Absolute, out Uri? next)
                        ? next
                        : new Uri("about:invalid");
                }
            }
        }

        return null;
    }

    private static async Task<byte[]?> ReadBodyAsync(HttpContent content, int maxBytes, CancellationToken cancellationToken)
    {
        if (content.Headers.ContentLength > maxBytes)
        {
            return null;
        }

        Stream stream = await content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
        await using (stream.ConfigureAwait(false))
        {
            MemoryStream body = new();
            await using (body.ConfigureAwait(false))
            {
                byte[] buffer = new byte[BUFFER_BYTES];
                int read;
                while ((read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false)) > 0)
                {
                    if (body.Length + read > maxBytes)
                    {
                        return null;
                    }

                    await body.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                }

                return body.ToArray();
            }
        }
    }

    private async Task<GitHubResponse> ReadAsync(HttpResponseMessage response, int maxBytes, CancellationToken cancellationToken)
    {
        string? entityTag = response.Headers.ETag?.ToString();
        if (response.StatusCode == HttpStatusCode.OK)
        {
            byte[]? body = await ReadBodyAsync(response.Content, maxBytes, cancellationToken).ConfigureAwait(false);
            return body is null
                ? GitHubResponse.Failed(RetryCategory.InvalidResponse, retryAfter: null)
                : new GitHubResponse(SourceStatus.Fetched, body, entityTag, RetryCategory.None, RetryAfter: null, NextPage(response));
        }

        TimeSpan? wait = RetryWait(response);
        return (int)response.StatusCode switch
        {
            304 => new GitHubResponse(SourceStatus.NotModified, Body: null, entityTag, RetryCategory.None, RetryAfter: null, Next: null),
            404 => new GitHubResponse(SourceStatus.NotFound, Body: null, EntityTag: null, RetryCategory.None, RetryAfter: null, Next: null),
            403 or 429 when wait is not null => GitHubResponse.Failed(RetryCategory.RateLimited, wait),
            429 => GitHubResponse.Failed(RetryCategory.RateLimited, retryAfter: null),
            >= 400 and < 500 => GitHubResponse.Failed(RetryCategory.ClientError, retryAfter: null),
            >= 500 => GitHubResponse.Failed(RetryCategory.ServerError, retryAfter: null),
            _ => GitHubResponse.Failed(RetryCategory.InvalidResponse, retryAfter: null),
        };
    }

    /// <summary>Reads how long the server asked Kynex to wait, from "Retry-After" or from an exhausted rate limit.</summary>
    /// <param name="response">The response.</param>
    /// <returns>The wait, or null when the server asked for none.</returns>
    public TimeSpan? RetryWait(HttpResponseMessage response)
    {
        DateTimeOffset now = time.GetUtcNow();
        if (response.Headers.RetryAfter is { } retryAfter)
        {
            TimeSpan wait = retryAfter.Delta ?? (retryAfter.Date - now) ?? TimeSpan.Zero;
            return wait > TimeSpan.Zero ? wait : TimeSpan.Zero;
        }

        if (!response.Headers.TryGetValues("X-RateLimit-Remaining", out IEnumerable<string>? remaining)
            || !string.Equals(string.Join(',', remaining), "0", StringComparison.Ordinal))
        {
            return null;
        }

        long reset = response.Headers.TryGetValues("X-RateLimit-Reset", out IEnumerable<string>? values)
            && long.TryParse(string.Join(',', values), NumberStyles.None, CultureInfo.InvariantCulture, out long seconds)
            ? seconds
            : 0;
        TimeSpan untilReset = DateTimeOffset.FromUnixTimeSeconds(Math.Min(reset, LAST_UNIX_SECOND)) - now;
        return untilReset > TimeSpan.Zero ? untilReset : TimeSpan.Zero;
    }
}

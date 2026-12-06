using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Infrastructure.Updates;

/// <summary>
/// Reads the public GitHub Releases of the pinned repository, the live revocation ledger and the release assets, with
/// unauthenticated GET requests (UPD-001 step 1, AC-042). It reads at most three pages of releases. A conditional
/// request on the first page uses the stored ETag. A 304 answer counts against the GitHub rate limit too.
/// </summary>
public sealed class GitHubReleaseSource : IReleaseSource, IDisposable
{
    private const string API_ACCEPT = "application/vnd.github+json";
    private const string RAW_ACCEPT = "application/vnd.github.raw+json";
    private const string ASSET_ACCEPT = "application/octet-stream";
    private const int MAX_PAGES = 3;
    private const int MAX_PAGE_BYTES = 2 * 1024 * 1024;

    private readonly GitHubHttp _http;
    private readonly Uri _releasesUri;
    private readonly Uri _ledgerUri;
    private readonly string _downloadsPath;

    /// <summary>Initializes a source.</summary>
    /// <param name="handler">The HTTP handler. It must not follow redirects. The caller keeps the ownership.</param>
    /// <param name="trust">The pinned trust anchor with the repository.</param>
    /// <param name="time">The clock, for the request timeout and the reset of a rate limit.</param>
    public GitHubReleaseSource(HttpMessageHandler handler, UpdateTrust trust, TimeProvider time)
    {
        ArgumentNullException.ThrowIfNull(handler);
        ArgumentNullException.ThrowIfNull(trust);
        ArgumentNullException.ThrowIfNull(time);
        _http = new GitHubHttp(handler, time);
        string root = "https://" + GitHubHttp.API_HOST + "/repos/" + trust.RepositoryOwner + "/" + trust.RepositoryName;
        _releasesUri = new Uri(root + "/releases?per_page=100");
        _ledgerUri = new Uri(root + "/contents/" + LiveLedgerPath + "?ref=main");
        _downloadsPath = "/" + trust.RepositoryOwner + "/" + trust.RepositoryName + "/releases/download/";
    }

    /// <summary>Gets the path of the live revocation ledger on the main branch of the repository.</summary>
    public static string LiveLedgerPath => "release/kynex-revocations.json";

    /// <summary>Creates the HTTP handler for the source. It follows no redirect and keeps no cookie.</summary>
    /// <returns>The handler. The caller owns it.</returns>
    public static HttpMessageHandler CreateHandler()
    {
        return new SocketsHttpHandler
        {
            AllowAutoRedirect = false,
            UseCookies = false,
            AutomaticDecompression = DecompressionMethods.All,
            ConnectTimeout = TimeSpan.FromSeconds(15),
            PooledConnectionLifetime = TimeSpan.FromMinutes(5),
        };
    }

    /// <inheritdoc/>
    public async Task<SourceResult<ReleaseList>> ListReleasesAsync(ReleaseListCache? cached, CancellationToken cancellationToken)
    {
        GitHubResponse first = await _http.GetAsync(_releasesUri, API_ACCEPT, cached?.EntityTag, MAX_PAGE_BYTES, cancellationToken).ConfigureAwait(false);
        if (first.Status == SourceStatus.Fetched)
        {
            return await ReadPagesAsync(first, cancellationToken).ConfigureAwait(false);
        }

        IReadOnlyList<PublishedRelease>? stored = first.Status == SourceStatus.NotModified && cached is not null ? GitHubReleaseJson.Parse(cached.Body.Span) : null;
        return first.Status switch
        {
            SourceStatus.NotModified when stored is not null => SourceResult.NotModified(new ReleaseList(stored, cached)),
            SourceStatus.Failed => SourceResult.Failed<ReleaseList>(first.Failure, first.RetryAfter),
            SourceStatus.NotFound => SourceResult.Failed<ReleaseList>(RetryCategory.ClientError),
            SourceStatus.NotModified or SourceStatus.Fetched => SourceResult.Failed<ReleaseList>(RetryCategory.InvalidResponse),
            _ => SourceResult.Failed<ReleaseList>(RetryCategory.InvalidResponse),
        };
    }

    /// <inheritdoc/>
    public async Task<SourceResult<byte[]>> GetLiveLedgerAsync(string? entityTag, CancellationToken cancellationToken)
    {
        GitHubResponse result = await _http.GetAsync(_ledgerUri, RAW_ACCEPT, entityTag, RevocationLedger.MaxBytes, cancellationToken).ConfigureAwait(false);
        return result.Status switch
        {
            SourceStatus.Fetched => SourceResult.Fetched(result.Body!, result.EntityTag),
            SourceStatus.NotModified when entityTag is not null => SourceResult.NotModified<byte[]>(),
            SourceStatus.NotFound => SourceResult.NotFound<byte[]>(),
            SourceStatus.Failed => SourceResult.Failed<byte[]>(result.Failure, result.RetryAfter),
            _ => SourceResult.Failed<byte[]>(RetryCategory.InvalidResponse),
        };
    }

    /// <inheritdoc/>
    public async Task<SourceResult<byte[]>> GetAssetAsync(ReleaseAsset asset, int maxBytes, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(asset);
        if (!GitHubHttp.IsAllowed(asset.DownloadUri)
            || !string.Equals(asset.DownloadUri.IdnHost, "github.com", StringComparison.OrdinalIgnoreCase)
            || !asset.DownloadUri.AbsolutePath.StartsWith(_downloadsPath, StringComparison.OrdinalIgnoreCase))
        {
            return SourceResult.Failed<byte[]>(RetryCategory.InvalidResponse);
        }

        GitHubResponse result = await _http.GetAsync(asset.DownloadUri, ASSET_ACCEPT, entityTag: null, maxBytes, cancellationToken).ConfigureAwait(false);
        return result.Status switch
        {
            SourceStatus.Fetched => SourceResult.Fetched(result.Body!),
            SourceStatus.NotFound => SourceResult.NotFound<byte[]>(),
            SourceStatus.Failed => SourceResult.Failed<byte[]>(result.Failure, result.RetryAfter),
            SourceStatus.NotModified => SourceResult.Failed<byte[]>(RetryCategory.InvalidResponse),
            _ => SourceResult.Failed<byte[]>(RetryCategory.InvalidResponse),
        };
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _http.Dispose();
    }

    private async Task<SourceResult<ReleaseList>> ReadPagesAsync(GitHubResponse first, CancellationToken cancellationToken)
    {
        List<PublishedRelease> releases = [];
        GitHubResponse page = first;
        for (int pages = 1; ; pages++)
        {
            IReadOnlyList<PublishedRelease>? parsed = GitHubReleaseJson.Parse(page.Body);
            if (parsed is null)
            {
                return SourceResult.Failed<ReleaseList>(RetryCategory.InvalidResponse);
            }

            releases.AddRange(parsed);
            if (page.Next is null || pages == MAX_PAGES)
            {
                break;
            }

            if (!GitHubHttp.IsAllowed(page.Next) || !string.Equals(page.Next.IdnHost, GitHubHttp.API_HOST, StringComparison.OrdinalIgnoreCase))
            {
                return SourceResult.Failed<ReleaseList>(RetryCategory.InvalidResponse);
            }

            page = await _http.GetAsync(page.Next, API_ACCEPT, entityTag: null, MAX_PAGE_BYTES, cancellationToken).ConfigureAwait(false);
            if (page.Status != SourceStatus.Fetched)
            {
                return SourceResult.Failed<ReleaseList>(page.Status == SourceStatus.Failed ? page.Failure : RetryCategory.InvalidResponse, page.RetryAfter);
            }
        }

        ReleaseListCache? cache = first.EntityTag is null ? null : new ReleaseListCache(first.EntityTag, GitHubReleaseJson.Write(releases));
        return SourceResult.Fetched(new ReleaseList(releases, cache), first.EntityTag);
    }
}

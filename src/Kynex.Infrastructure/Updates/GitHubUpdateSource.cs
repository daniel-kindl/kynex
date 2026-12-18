using System;
using System.Buffers;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Infrastructure.Updates;

/// <summary>
/// The GitHub side of the updater (R20, R21, R23). It reads the latest release of daniel-kindl/kynex with one
/// unauthenticated request to the GitHub API, and it downloads an APK only from an HTTPS address on github.com. GitHub
/// redirects that address to its asset host, and Kynex follows only a redirect to HTTPS on a GitHub host. A request
/// carries no token and no identifier of the user.
/// </summary>
/// <param name="client">The HTTP client. The host owns it.</param>
/// <param name="appVersion">The installed version, for the User-Agent header that GitHub requires.</param>
public sealed class GitHubUpdateSource(HttpClient client, string appVersion) : IReleaseFeed, IApkDownloader
{
    private const string DOWNLOAD_HOST = "github.com";
    private const int BUFFER_SIZE = 81920;
    private const int MAX_REQUESTS = 5;
    private const string ASSET_HOST_SUFFIX = ".githubusercontent.com";
    private static readonly Uri s_latest = new("https://api.github.com/repos/daniel-kindl/kynex/releases/latest");

    private readonly HttpClient _client = client ?? throw new ArgumentNullException(nameof(client));
    private readonly ProductInfoHeaderValue _agent = new("Kynex", string.IsNullOrEmpty(appVersion) ? "0" : appVersion);

    /// <inheritdoc/>
    public async Task<PublishedRelease?> GetLatestAsync(CancellationToken cancellationToken)
    {
        using HttpRequestMessage request = new(HttpMethod.Get, s_latest);
        request.Headers.UserAgent.Add(_agent);
        request.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/vnd.github+json"));
        try
        {
            using HttpResponseMessage response = await _client.SendAsync(request, cancellationToken).ConfigureAwait(false);
            if (response.StatusCode == HttpStatusCode.NotFound)
            {
                return null;
            }

            if (!response.IsSuccessStatusCode)
            {
                throw new UpdateSourceException("GitHub answered " + ((int)response.StatusCode).ToString(CultureInfo.InvariantCulture) + ".");
            }

            Stream body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using (body.ConfigureAwait(false))
            {
                using JsonDocument document = await JsonDocument.ParseAsync(body, cancellationToken: cancellationToken).ConfigureAwait(false);
                return GitHubReleaseJson.Read(document.RootElement);
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or JsonException or InvalidOperationException or KeyNotFoundException or FormatException or IOException)
        {
            throw new UpdateSourceException("The latest release could not be read.", exception);
        }
        catch (TaskCanceledException exception) when (!cancellationToken.IsCancellationRequested)
        {
            throw new UpdateSourceException("GitHub did not answer in time.", exception);
        }
    }

    /// <inheritdoc/>
    public async Task<DownloadOutcome> DownloadAsync(ReleaseAsset asset, string path, IProgress<double> progress, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(asset);
        ArgumentNullException.ThrowIfNull(progress);
        if (asset.DownloadUrl is not { Scheme: "https", Host: DOWNLOAD_HOST } || asset.Size <= 0)
        {
            return DownloadOutcome.Failed;
        }

        try
        {
            using HttpResponseMessage? response = await FollowAsync(asset.DownloadUrl, cancellationToken).ConfigureAwait(false);
            if (response is not { IsSuccessStatusCode: true })
            {
                return DownloadOutcome.Failed;
            }

            Stream body = await response.Content.ReadAsStreamAsync(cancellationToken).ConfigureAwait(false);
            await using (body.ConfigureAwait(false))
            {
                return await SaveAsync(body, asset, path, progress, cancellationToken).ConfigureAwait(false);
            }
        }
        catch (Exception exception) when (exception is HttpRequestException or IOException or UnauthorizedAccessException)
        {
            return DownloadOutcome.Failed;
        }
        catch (TaskCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return DownloadOutcome.Failed;
        }
    }

    /// <summary>
    /// Sends the request and follows each redirect by hand, so Kynex checks each address before it asks it. The host
    /// client does not follow redirects. Each address must be HTTPS on github.com or a host of githubusercontent.com.
    /// </summary>
    /// <param name="address">The first address, on github.com.</param>
    /// <param name="cancellationToken">Cancels the requests.</param>
    /// <returns>The last answer, or null when a redirect leaves GitHub or there are too many.</returns>
    private async Task<HttpResponseMessage?> FollowAsync(Uri address, CancellationToken cancellationToken)
    {
        Uri next = address;
        for (int hop = 0; hop < MAX_REQUESTS; hop++)
        {
            using HttpRequestMessage request = new(HttpMethod.Get, next);
            request.Headers.UserAgent.Add(_agent);
            HttpResponseMessage response = await _client.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false);
            if ((int)response.StatusCode is < 300 or > 399)
            {
                return response;
            }

            Uri? location = response.Headers.Location;
            response.Dispose();
            if (location is not { IsAbsoluteUri: true, Scheme: "https" } || !IsGitHubHost(location.Host))
            {
                return null;
            }

            next = location;
        }

        return null;
    }

    private static bool IsGitHubHost(string host)
    {
        return string.Equals(host, DOWNLOAD_HOST, StringComparison.OrdinalIgnoreCase)
            || host.EndsWith(ASSET_HOST_SUFFIX, StringComparison.OrdinalIgnoreCase);
    }

    private static async Task<DownloadOutcome> SaveAsync(Stream body, ReleaseAsset asset, string path, IProgress<double> progress, CancellationToken cancellationToken)
    {
        using IncrementalHash hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        byte[] buffer = ArrayPool<byte>.Shared.Rent(BUFFER_SIZE);
        long written = 0;
        try
        {
            FileStream file = new(path, FileMode.Create, FileAccess.Write, FileShare.None, BUFFER_SIZE, useAsync: true);
            await using (file.ConfigureAwait(false))
            {
                int read;
                while ((read = await body.ReadAsync(buffer.AsMemory(0, BUFFER_SIZE), cancellationToken).ConfigureAwait(false)) > 0)
                {
                    if (written + read > asset.Size)
                    {
                        // Never write past the size that GitHub gives.
                        return DownloadOutcome.Mismatch;
                    }

                    await file.WriteAsync(buffer.AsMemory(0, read), cancellationToken).ConfigureAwait(false);
                    hash.AppendData(buffer, 0, read);
                    written += read;
                    progress.Report((double)written / asset.Size);
                }

                await file.FlushAsync(cancellationToken).ConfigureAwait(false);
            }
        }
        finally
        {
            ArrayPool<byte>.Shared.Return(buffer);
        }

        bool sameDigest = asset.Sha256 is null || string.Equals(Convert.ToHexStringLower(hash.GetHashAndReset()), asset.Sha256, StringComparison.Ordinal);
        return written == asset.Size && sameDigest ? DownloadOutcome.Done : DownloadOutcome.Mismatch;
    }
}

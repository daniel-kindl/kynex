using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>
/// A fake of the public GitHub endpoints that the update check reads, in the shape of the live API (checked on 2026-12-05).
/// An asset download answers with a redirect to the asset host, as GitHub does. All data is synthetic.
/// </summary>
internal sealed class FakeGitHub : HttpMessageHandler
{
    public const string API_ROOT = "https://api.github.com/repos/daniel-kindl/kynex";
    public const string ASSET_HOST = "https://release-assets.githubusercontent.com/github-production-release-asset/1/";

    private readonly JsonArray _releases = [];
    private readonly Dictionary<string, byte[]> _downloads = [with(StringComparer.Ordinal)];
    private int _nextId = 100;

    public Func<HttpRequestMessage, HttpResponseMessage?>? Override { get; set; }

    public byte[]? LiveLedger { get; set; }

    public List<HttpRequestMessage> Requests { get; } = [];

    public static string ListUri => API_ROOT + "/releases?per_page=100";

    public static string LedgerUri => API_ROOT + "/contents/release/kynex-revocations.json?ref=main";

    public static string DownloadUri(string tag, string name)
    {
        return "https://github.com/daniel-kindl/kynex/releases/download/" + tag + "/" + name;
    }

    public static HttpResponseMessage Respond(HttpStatusCode status, byte[] body, string? entityTag = null)
    {
        HttpResponseMessage response = new(status) { Content = new ByteArrayContent(body) };
        if (entityTag is not null)
        {
            response.Headers.ETag = EntityTagHeaderValue.Parse(entityTag);
        }

        return response;
    }

    public static HttpResponseMessage Page(string tag)
    {
        JsonObject release = new()
        {
            ["url"] = API_ROOT + "/releases/1",
            ["tag_name"] = tag,
            ["draft"] = false,
            ["prerelease"] = false,
            ["assets"] = new JsonArray(),
        };
        return Respond(HttpStatusCode.OK, Encoding.UTF8.GetBytes(new JsonArray(release).ToJsonString()), "\"page-" + tag + "\"");
    }

    public static HttpResponseMessage WithLink(HttpResponseMessage response, string next)
    {
        response.Headers.Add("Link", "<" + next + ">; rel=\"next\", <https://api.github.com/repositories/42/releases?page=9>; rel=\"last\"");
        return response;
    }

    public static HttpResponseMessage Redirect(string location)
    {
        HttpResponseMessage response = new(HttpStatusCode.Found);
        response.Headers.Location = new Uri(location);
        return response;
    }

    public static string Tag(byte[] body)
    {
        return "W/\"" + Convert.ToHexStringLower(SHA256.HashData(body)) + "\"";
    }

    public static string StrongTag(byte[] body)
    {
        return "\"" + Convert.ToHexStringLower(SHA256.HashData(body)) + "\"";
    }

    public void Publish(Ed25519TestSigner signer, string version, int versionCode, long sequence, LedgerFields ledger, byte[]? apk = null)
    {
        ArgumentNullException.ThrowIfNull(signer);
        string tag = "v" + version;
        ManifestFields fields = apk is null ? new ManifestFields(version, versionCode, sequence) : SyntheticApk.Fields(apk, version, versionCode, sequence);
        byte[] manifest = MetadataFixtures.Manifest(fields);
        JsonArray assets =
        [
            apk is null
                ? Asset(tag, fields.ApkName, fields.ApkSize, "sha256:" + fields.ApkSha256)
                : Asset(tag, fields.ApkName, apk),
            Asset(tag, ReleaseCatalog.ManifestAssetName, manifest),
            Asset(tag, ReleaseCatalog.SignatureAssetName, signer.Sign(manifest)),
            Asset(tag, ReleaseCatalog.LedgerAssetName, signer.SignedEnvelope(ledger)),
        ];
        int id = _nextId++;
        _releases.Insert(0, new JsonObject
        {
            ["url"] = API_ROOT + "/releases/" + id.ToString(CultureInfo.InvariantCulture),
            ["html_url"] = "https://github.com/daniel-kindl/kynex/releases/tag/" + tag,
            ["id"] = id,
            ["tag_name"] = tag,
            ["target_commitish"] = "main",
            ["name"] = "Kynex " + version,
            ["draft"] = false,
            ["immutable"] = true,
            ["prerelease"] = false,
            ["created_at"] = "2026-12-01T10:00:00Z",
            ["published_at"] = "2026-12-01T10:05:00Z",
            ["assets"] = assets,
            ["body"] = "Synthetic release notes.",
        });
    }

    public void AddRaw(JsonObject release)
    {
        _releases.Insert(0, release);
    }

    public byte[] ReleasesBody()
    {
        return Encoding.UTF8.GetBytes(_releases.ToJsonString());
    }

    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        return Task.FromResult(Answer(request));
    }

    private static string NotFoundBody => /*lang=json*/ """{"message":"Not Found","documentation_url":"https://docs.github.com/rest","status":"404"}""";

    private HttpResponseMessage Answer(HttpRequestMessage request)
    {
        ArgumentNullException.ThrowIfNull(request);
        Requests.Add(request);
        if (Override?.Invoke(request) is { } overridden)
        {
            overridden.RequestMessage = request;
            return overridden;
        }

        HttpResponseMessage routed = Route(request);
        routed.RequestMessage = request;
        return routed;
    }

    private HttpResponseMessage Route(HttpRequestMessage request)
    {
        string uri = request.RequestUri!.AbsoluteUri;
        string? ifNoneMatch = request.Headers.IfNoneMatch.FirstOrDefault()?.ToString();
        if (string.Equals(uri, ListUri, StringComparison.Ordinal))
        {
            byte[] body = ReleasesBody();
            return string.Equals(ifNoneMatch, Tag(body), StringComparison.Ordinal)
                ? Respond(HttpStatusCode.NotModified, [], Tag(body))
                : Respond(HttpStatusCode.OK, body, Tag(body));
        }

        if (string.Equals(uri, LedgerUri, StringComparison.Ordinal))
        {
            return LiveLedger switch
            {
                null => Respond(HttpStatusCode.NotFound, Encoding.UTF8.GetBytes(NotFoundBody)),
                { } live when string.Equals(ifNoneMatch, Tag(live), StringComparison.Ordinal) => Respond(HttpStatusCode.NotModified, [], Tag(live)),
                { } live => Respond(HttpStatusCode.OK, live, Tag(live)),
            };
        }

        if (uri.StartsWith(ASSET_HOST, StringComparison.Ordinal))
        {
            return _downloads.TryGetValue(uri, out byte[]? bytes)
                ? Ranged(request, bytes)
                : Respond(HttpStatusCode.NotFound, Encoding.UTF8.GetBytes(NotFoundBody));
        }

        if (_downloads.TryGetValue(uri, out byte[]? asset))
        {
            HttpResponseMessage redirect = new(HttpStatusCode.Found);
            redirect.Headers.Location = new Uri(ASSET_HOST + Convert.ToHexStringLower(SHA256.HashData(Encoding.UTF8.GetBytes(uri))) + "?sp=r&sv=2018-11-09");
            _downloads[redirect.Headers.Location.AbsoluteUri] = asset;
            return redirect;
        }

        return Respond(HttpStatusCode.NotFound, Encoding.UTF8.GetBytes(NotFoundBody));
    }

    private static HttpResponseMessage Ranged(HttpRequestMessage request, byte[] bytes)
    {
        string entityTag = StrongTag(bytes);
        long? from = request.Headers.Range?.Ranges.FirstOrDefault()?.From;
        string? ifRange = request.Headers.IfRange?.EntityTag?.ToString();
        if (from is not { } start || (ifRange is not null && !string.Equals(ifRange, entityTag, StringComparison.Ordinal)))
        {
            return Respond(HttpStatusCode.OK, bytes, entityTag);
        }

        if (start >= bytes.Length)
        {
            return Respond(HttpStatusCode.RequestedRangeNotSatisfiable, []);
        }

        HttpResponseMessage partial = Respond(HttpStatusCode.PartialContent, bytes[(int)start..], entityTag);
        partial.Content.Headers.ContentRange = new ContentRangeHeaderValue(start, bytes.Length - 1, bytes.Length);
        return partial;
    }

    private JsonObject Asset(string tag, string name, byte[] bytes)
    {
        _downloads[DownloadUri(tag, name)] = bytes;
        return Asset(tag, name, bytes.Length, "sha256:" + Convert.ToHexStringLower(SHA256.HashData(bytes)));
    }

    private JsonObject Asset(string tag, string name, long size, string digest)
    {
        int id = _nextId++;
        return new JsonObject
        {
            ["url"] = API_ROOT + "/releases/assets/" + id.ToString(CultureInfo.InvariantCulture),
            ["id"] = id,
            ["name"] = name,
            ["label"] = string.Empty,
            ["content_type"] = "application/octet-stream",
            ["state"] = "uploaded",
            ["size"] = size,
            ["digest"] = digest,
            ["download_count"] = 0,
            ["created_at"] = "2026-12-01T10:01:00Z",
            ["updated_at"] = "2026-12-01T10:01:00Z",
            ["browser_download_url"] = DownloadUri(tag, name),
        };
    }
}

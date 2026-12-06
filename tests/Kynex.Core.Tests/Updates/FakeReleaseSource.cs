using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;

namespace Kynex.Core.Tests.Updates;

/// <summary>An in-memory release source. Published release assets never change after Publish.</summary>
/// <param name="signer">The test signer of the metadata.</param>
internal sealed class FakeReleaseSource(FakeMetadataSigner signer) : IReleaseSource
{
    private readonly List<PublishedRelease> _releases = [];
    private readonly Dictionary<string, byte[]> _assets = [with(StringComparer.Ordinal)];

    public FakeMetadataSigner Signer { get; } = signer;

    public byte[]? LiveLedger { get; set; }

    public RetryCategory ListFailure { get; set; }

    public RetryCategory LedgerFailure { get; set; }

    public RetryCategory AssetFailure { get; set; }

    public TimeSpan? RetryAfter { get; set; }

    public string ListEntityTag { get; set; } = "\"list-1\"";

    public int ListRequests { get; private set; }

    public int ListNotModified { get; private set; }

    public int LedgerRequests { get; private set; }

    public int LedgerNotModified { get; private set; }

    public List<string> AssetRequests { get; } = [];

    public void Publish(string version, int versionCode, long sequence, LedgerFields? ledger = null, Func<ManifestFields, ManifestFields>? change = null, string notes = "", byte[]? apk = null)
    {
        ManifestFields fields = apk is null ? new(version, versionCode, sequence) : SyntheticApk.Fields(apk, version, versionCode, sequence);
        byte[] manifest = MetadataFixtures.Manifest(change is null ? fields : change(fields));
        PublishedRelease release = ReleaseFixtures.Complete(version) with { Notes = notes };
        if (apk is not null)
        {
            release = release.ChangeAsset(fields.ApkName, asset => asset with { Size = apk.Length, Digest = "sha256:" + fields.ApkSha256 });
        }

        _releases.Add(release);
        _assets[Key(release.Tag, ReleaseCatalog.ManifestAssetName)] = manifest;
        _assets[Key(release.Tag, ReleaseCatalog.SignatureAssetName)] = Signer.Sign(manifest);
        _assets[Key(release.Tag, ReleaseCatalog.LedgerAssetName)] = Signer.SignedEnvelope(ledger ?? new LedgerFields(1, new DateTimeOffset(2026, 12, 1, 0, 0, 0, TimeSpan.Zero)));
    }

    public void RemoveAsset(string tag, string name)
    {
        _ = _assets.Remove(Key(tag, name));
    }

    public void Add(PublishedRelease release)
    {
        _releases.Add(release);
    }

    public Task<SourceResult<ReleaseList>> ListReleasesAsync(ReleaseListCache? cached, CancellationToken cancellationToken)
    {
        ListRequests++;
        if (ListFailure != RetryCategory.None)
        {
            return Task.FromResult(SourceResult.Failed<ReleaseList>(ListFailure, RetryAfter));
        }

        if (cached is not null && string.Equals(cached.EntityTag, ListEntityTag, StringComparison.Ordinal))
        {
            ListNotModified++;
            return Task.FromResult(SourceResult.NotModified(new ReleaseList([.. _releases], cached)));
        }

        ReleaseListCache cache = new(ListEntityTag, Encoding.ASCII.GetBytes("releases"));
        return Task.FromResult(SourceResult.Fetched(new ReleaseList([.. _releases], cache), ListEntityTag));
    }

    public Task<SourceResult<byte[]>> GetLiveLedgerAsync(string? entityTag, CancellationToken cancellationToken)
    {
        LedgerRequests++;
        if (LedgerFailure != RetryCategory.None)
        {
            return Task.FromResult(SourceResult.Failed<byte[]>(LedgerFailure, RetryAfter));
        }

        if (LiveLedger is null)
        {
            return Task.FromResult(SourceResult.NotFound<byte[]>());
        }

        string current = "\"" + Convert.ToHexStringLower(System.Security.Cryptography.SHA256.HashData(LiveLedger)) + "\"";
        if (string.Equals(entityTag, current, StringComparison.Ordinal))
        {
            LedgerNotModified++;
            return Task.FromResult(SourceResult.NotModified<byte[]>());
        }

        return Task.FromResult(SourceResult.Fetched(LiveLedger.ToArray(), current));
    }

    public Task<SourceResult<byte[]>> GetAssetAsync(ReleaseAsset asset, int maxBytes, CancellationToken cancellationToken)
    {
        string tag = asset.DownloadUri.Segments[^2].TrimEnd('/');
        AssetRequests.Add(tag + "/" + asset.Name);
        byte[]? bytes = _assets.GetValueOrDefault(Key(tag, asset.Name));
        return Task.FromResult(AssetFailure switch
        {
            RetryCategory.None when bytes is not null && bytes.Length <= maxBytes => SourceResult.Fetched(bytes.ToArray()),
            RetryCategory.None => SourceResult.NotFound<byte[]>(),
            RetryCategory.Offline or RetryCategory.RateLimited or RetryCategory.ServerError or RetryCategory.ClientError or RetryCategory.InvalidResponse
                => SourceResult.Failed<byte[]>(AssetFailure),
            _ => SourceResult.Failed<byte[]>(AssetFailure),
        });
    }

    public IReadOnlyList<string> ManifestRequests()
    {
        return [.. AssetRequests.Where(request => request.EndsWith("/" + ReleaseCatalog.ManifestAssetName, StringComparison.Ordinal))];
    }

    private static string Key(string tag, string name)
    {
        return tag + "/" + name;
    }
}

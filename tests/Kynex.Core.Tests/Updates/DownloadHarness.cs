using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

/// <summary>The fakes and helpers of the download tests: an APK server, a memory store, a clock and recorded delays.</summary>
internal sealed class DownloadHarness : IDisposable
{
    public const int SIZE = 300_000;

    public static readonly DateTimeOffset Start = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    private readonly FakeMetadataSigner _signer = new();

    public DownloadHarness()
    {
        Source = new FakeApkSource(Apk);
        Downloader = CreateDownloader();
    }

    public byte[] Apk { get; } = SyntheticApk.Bytes(SIZE);

    public FakeApkSource Source { get; }

    public MemoryDownloadStore Store { get; } = new();

    public RecordingDownloadListener Listener { get; } = new();

    public ManualTimeProvider Time { get; } = new(Start);

    public List<TimeSpan> Delays { get; } = [];

    public List<DownloadProgress> Progress { get; } = [];

    public UpdateDownloader Downloader { get; }

    public void Dispose()
    {
        Downloader.Dispose();
    }

    public static ApkResponse Unknown(ApkResponse response)
    {
        return ApkResponse.WithBody(response.Status, response.Body!, response.Headers with { Length = null });
    }

    public void AssertEmpty()
    {
        Assert.Null(Store.Record);
        Assert.False(Store.HasPartial);
        Assert.Null(Store.Verified);
    }

    public void SeedPartial(UpdateCandidate candidate, byte[] bytes, long recorded, string? entityTag = FakeApkSource.ENTITY_TAG)
    {
        Store.Record = DownloadRecord.Start(candidate.Manifest, Start) with { EntityTag = entityTag, PartialBytes = recorded };
        Store.SeedPartial(bytes);
    }

    public Task<DownloadResult> DownloadAsync(UpdateCandidate candidate)
    {
        return Downloader.DownloadAsync(candidate, new ListProgress(Progress), CancellationToken.None);
    }

    public UpdateCandidate Candidate(byte[] bytes, string version = "1.2.0", int versionCode = 12, long sequence = 3)
    {
        byte[] manifest = MetadataFixtures.Manifest(SyntheticApk.Fields(bytes, version, versionCode, sequence));
        UpdateManifest read = UpdateManifest.Read(manifest, _signer.Sign(manifest), _signer.Trust, _signer).Value!;
        return new UpdateCandidate(read, ReleaseFixtures.Asset(read.Tag, read.ApkName, read.ApkSize, "sha256:" + read.ApkSha256));
    }

    public UpdateDownloader CreateDownloader(double jitter = 1)
    {
        return new UpdateDownloader(
            Source,
            Store,
            Time,
            Listener,
            () => jitter,
            (delay, _) =>
            {
                Delays.Add(delay);
                return Task.CompletedTask;
            });
    }

    private sealed class ListProgress(List<DownloadProgress> list) : IProgress<DownloadProgress>
    {
        public void Report(DownloadProgress value)
        {
            list.Add(value);
        }
    }
}

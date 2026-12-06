using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>A GitHub APK source on a fake GitHub with one release that has a synthetic APK. It disposes each response.</summary>
internal sealed class ApkSourceHarness : IAsyncDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    private readonly List<ApkResponse> _opened = [];

    public ApkSourceHarness()
    {
        Ed25519TestSigner signer = new();
        GitHub.Publish(signer, "1.2.0", 12, 2, new LedgerFields(1, Start), Apk);
        Source = new GitHubApkSource(GitHub, signer.Trust, Time, StallTimeout);
    }

    /// <summary>Gets the stall timeout of the source.</summary>
    public static TimeSpan StallTimeout { get; } = TimeSpan.FromMilliseconds(200);

    /// <summary>Gets the clock of the source. Its timers, also the stall timeout, fire only when a test moves it.</summary>
    public ManualTimeProvider Time { get; } = new(Start);

    public FakeGitHub GitHub { get; } = new();

    public byte[] Apk { get; } = SyntheticApk.Bytes(100_000);

    public GitHubApkSource Source { get; }

    public string EntityTag => FakeGitHub.StrongTag(Apk);

    public ReleaseAsset Asset => new(
        MetadataFixtures.ApkName("1.2.0"),
        Apk.Length,
        IsUploaded: true,
        "sha256:" + SyntheticApk.Sha256(Apk),
        new Uri(FakeGitHub.DownloadUri("v1.2.0", MetadataFixtures.ApkName("1.2.0"))));

    public static async Task<byte[]> ReadAllAsync(Stream body)
    {
        ArgumentNullException.ThrowIfNull(body);
        MemoryStream copy = new();
        await using (copy.ConfigureAwait(false))
        {
            await body.CopyToAsync(copy, TestContext.Current.CancellationToken).ConfigureAwait(false);
            return copy.ToArray();
        }
    }

    public Task<ApkResponse> OpenAsync(ApkRange? range = null)
    {
        return OpenAsync(Asset, range, TestContext.Current.CancellationToken);
    }

    public async Task<ApkResponse> OpenAsync(ReleaseAsset asset, ApkRange? range, CancellationToken cancellationToken = default)
    {
        ApkResponse response = await Source.OpenAsync(asset, range, cancellationToken).ConfigureAwait(false);
        _opened.Add(response);
        return response;
    }

    public async ValueTask DisposeAsync()
    {
        foreach (ApkResponse response in _opened)
        {
            await response.DisposeAsync().ConfigureAwait(false);
        }

        Source.Dispose();
        GitHub.Dispose();
    }
}

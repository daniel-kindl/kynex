using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>AC-045 and AC-046 on the real adapters. All data is synthetic.</summary>
public sealed class UpdateDownloadEndToEndTests : IDisposable
{
    private readonly DownloadRig _rig = new();

    public void Dispose()
    {
        _rig.Dispose();
    }

    [Fact]
    public async Task ARequestedDownloadResumesAfterABrokenConnectionAndIsVerifiedAsync()
    {
        _rig.BreakFirstApkBodyAfter(120_000);

        DownloadResult? result = await _rig.RunAsync(async center =>
        {
            UpdateStatus status = await center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None).ConfigureAwait(false);
            Assert.DoesNotContain(_rig.GitHub.Requests, ApkRequests.IsApk);
            Assert.True(await center.RequestDownloadAsync(status.Candidate!, CancellationToken.None).ConfigureAwait(false));
            return await center.RunTransferAsync(CancellationToken.None).ConfigureAwait(false);
        });

        Assert.Equal(DownloadOutcome.Ready, result!.Outcome);
        Assert.Equal(_rig.Apk, await File.ReadAllBytesAsync(Path.Combine(_rig.Downloads, "kynex-update.apk"), TestContext.Current.CancellationToken));
        HttpRequestMessage resume = _rig.GitHub.Requests.Last(ApkRequests.IsApk);
        Assert.Equal(120_000, resume.Headers.Range!.Ranges.Single().From);
        Assert.Contains(_rig.Logger.Entries, entry => entry.EventId.Id == 64);
        Assert.Contains(_rig.Logger.Entries, entry => entry.EventId.Id == 66 && entry.Message.Contains("Ready", StringComparison.Ordinal));
        Assert.DoesNotContain("http", _rig.LogText, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(FakeGitHub.StrongTag(_rig.Apk), _rig.LogText, StringComparison.Ordinal);
        Assert.DoesNotContain(_rig.Folder, _rig.LogText, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AReadyApkStaysAfterARestartAndARevocationRemovesItAsync()
    {
        _ = await _rig.RunAsync(async center =>
        {
            UpdateStatus status = await center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None).ConfigureAwait(false);
            _ = await center.RequestDownloadAsync(status.Candidate!, CancellationToken.None).ConfigureAwait(false);
            return await center.RunTransferAsync(CancellationToken.None).ConfigureAwait(false);
        });

        UpdatePhase afterRestart = await _rig.RunAsync(async center =>
        {
            await center.StartAsync(CancellationToken.None).ConfigureAwait(false);
            UpdatePhase phase = center.Snapshot.Phase;
            _rig.GitHub.LiveLedger = _rig.Signer.SignedEnvelope(new LedgerFields(3, DownloadRig.Start.AddHours(-1)) { Versions = ["1.2.0"] });
            _ = await center.CheckAsync(UpdateCheckTrigger.Manual, CancellationToken.None).ConfigureAwait(false);
            return phase;
        });

        Assert.Equal(UpdatePhase.Ready, afterRestart);
        Assert.Empty(Directory.GetFileSystemEntries(_rig.Downloads));
        Assert.Contains(_rig.Logger.Entries, entry => entry.EventId.Id == 68 && entry.Message.Contains("Revoked", StringComparison.Ordinal));
    }

    [Fact]
    public async Task OfflineTheTransferDownloadsNothingAsync()
    {
        DownloadResult? result = await _rig.RunAsync(async center =>
        {
            UpdateStatus status = await center.CheckAsync(UpdateCheckTrigger.Scheduled, CancellationToken.None).ConfigureAwait(false);
            _ = await center.RequestDownloadAsync(status.Candidate!, CancellationToken.None).ConfigureAwait(false);
            _rig.GitHub.Override = _ => throw new HttpRequestException("synthetic network failure");
            return await center.RunTransferAsync(CancellationToken.None).ConfigureAwait(false);
        });

        Assert.Equal(DownloadFailure.CheckFailed, result!.Failure);
        Assert.DoesNotContain(_rig.GitHub.Requests, ApkRequests.IsApk);
        Assert.Contains(_rig.Logger.Entries, entry => entry.EventId.Id == 67);
    }
}

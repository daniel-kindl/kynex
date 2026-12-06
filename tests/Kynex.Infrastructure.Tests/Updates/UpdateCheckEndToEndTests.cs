using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>The update check with the real verifier, the SQLite store, the GitHub source and a fake GitHub.</summary>
public sealed class UpdateCheckEndToEndTests : IDisposable
{
    private static readonly DateTimeOffset Start = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);
    private readonly Ed25519TestSigner _signer = new();
    private readonly FakeGitHub _github = new();
    private readonly TemporaryDatabase _database = new();
    private readonly ManualTimeProvider _time = new(Start);
    private readonly CollectingLogger<UpdateCheckLog> _logger = new();
    private readonly InstalledRelease _installed = new(ReleaseVersion.Parse("1.0.0")!, 10, 36, ["arm64-v8a"]);

    [Fact]
    public async Task SkipsARevokedNewestReleaseAndSelectsTheNewerSafeReleaseAsync()
    {
        _github.Publish(_signer, "1.2.0", 12, 2, new LedgerFields(1, Start.AddDays(-3)));
        _github.Publish(_signer, "1.3.0", 13, 3, new LedgerFields(1, Start.AddDays(-1)));
        _github.LiveLedger = _signer.SignedEnvelope(new LedgerFields(2, Start.AddHours(-2)) { Versions = ["1.3.0"] });

        UpdateStatus status = await CheckAsync(UpdateCheckTrigger.Manual);

        Assert.Equal(UpdateCheckOutcome.Completed, status.Outcome);
        Assert.Equal(ReleaseVersion.Parse("1.2.0"), status.Candidate!.Manifest.Version);
        Assert.Equal(new Uri(FakeGitHub.DownloadUri("v1.2.0", MetadataFixtures.ApkName("1.2.0"))), status.Candidate.Apk.DownloadUri);
        Assert.Equal(RevocationState.Fresh, status.Revocation);
        Assert.Equal(2, status.LedgerSequence);
        Assert.DoesNotContain(_github.Requests, request => request.RequestUri!.AbsoluteUri.Contains("v1.3.0/" + ReleaseCatalog.ManifestAssetName, StringComparison.Ordinal));
        Assert.All(_github.Requests, request => Assert.Null(request.Headers.Authorization));
    }

    [Fact]
    public async Task KeepsTheTrustedLedgerAcrossRestartsAndOfflineAsync()
    {
        _github.Publish(_signer, "1.2.0", 12, 2, new LedgerFields(1, Start.AddDays(-3)));
        _github.LiveLedger = _signer.SignedEnvelope(new LedgerFields(4, Start.AddHours(-2)) { Versions = ["1.0.0"] });
        _ = await CheckAsync(UpdateCheckTrigger.Manual);

        _github.Override = _ => throw new System.Net.Http.HttpRequestException("synthetic network failure");
        UpdateStatus offline = await CheckAsync(UpdateCheckTrigger.Manual);

        Assert.Equal(UpdateCheckOutcome.Failed, offline.Outcome);
        Assert.Equal(RetryCategory.Offline, offline.Failure);
        Assert.True(offline.IsCached);
        Assert.True(offline.InstalledRevoked);
        Assert.Equal(RevocationState.CachedOnly, offline.Revocation);
        Assert.Equal(4, offline.LedgerSequence);
        Assert.Equal(ReleaseVersion.Parse("1.2.0"), offline.Candidate!.Manifest.Version);
    }

    [Fact]
    public async Task RefusesAReplayedLedgerAfterARestartAsync()
    {
        _github.Publish(_signer, "1.2.0", 12, 2, new LedgerFields(1, Start.AddDays(-3)));
        byte[] older = _signer.SignedEnvelope(new LedgerFields(4, Start.AddHours(-3)));
        _github.LiveLedger = _signer.SignedEnvelope(new LedgerFields(5, Start.AddHours(-2)));
        _ = await CheckAsync(UpdateCheckTrigger.Manual);

        _github.LiveLedger = older;
        UpdateStatus replayed = await CheckAsync(UpdateCheckTrigger.Manual);

        Assert.Equal(RevocationState.Rejected, replayed.Revocation);
        Assert.Null(replayed.Candidate);
        Assert.Contains(_logger.Entries, entry => entry.EventId.Id == 61 && entry.Message.Contains("Replayed", StringComparison.Ordinal));
    }

    [Fact]
    public async Task TheLogHasNoUrlBodyOrEntityTagAsync()
    {
        _github.Publish(_signer, "1.2.0", 12, 2, new LedgerFields(1, Start.AddDays(-3)));
        _github.LiveLedger = _signer.SignedEnvelope(new LedgerFields(2, Start.AddHours(-2)));
        _ = await CheckAsync(UpdateCheckTrigger.Manual);
        _ = await CheckAsync(UpdateCheckTrigger.Manual);

        Assert.NotEmpty(_logger.Entries);
        string text = string.Join('\n', _logger.Entries.Select(entry => entry.AllText));
        Assert.DoesNotContain("http", text, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain(FakeGitHub.Tag(_github.LiveLedger), text, StringComparison.Ordinal);
        Assert.DoesNotContain(FakeGitHub.Tag(_github.ReleasesBody()), text, StringComparison.Ordinal);
        Assert.DoesNotContain("ledger\"", text, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        _github.Dispose();
        _database.Dispose();
    }

    private async Task<UpdateStatus> CheckAsync(UpdateCheckTrigger trigger)
    {
        using GitHubReleaseSource source = new(_github, _signer.Trust, _time);
        using UpdateChecker checker = new(
            _signer.Trust,
            source,
            SqliteUpdateStateStore.Open(_database.Path),
            new Ed25519MetadataVerifier(),
            _time,
            new UpdateCheckLog(_logger));
        return await checker.CheckAsync(trigger, _installed, CancellationToken.None).ConfigureAwait(false);
    }
}

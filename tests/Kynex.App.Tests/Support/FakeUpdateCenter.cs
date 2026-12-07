using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;

namespace Kynex.App.Tests.Support;

/// <summary>An update center with a snapshot that the test sets. It records each request of the screens.</summary>
internal sealed class FakeUpdateCenter : IUpdateCenter
{
    private static readonly UpdateTrust s_trust = new(MetadataFixtures.Repository, MetadataFixtures.ApplicationId, new byte[32], MetadataFixtures.CertificateSha256);

    public event EventHandler? Changed;

    public UpdateSnapshot Snapshot
    {
        get;
        set
        {
            field = value;
            Changed?.Invoke(this, EventArgs.Empty);
        }
    } = UpdateSnapshot.Initial;

    public List<string> Calls { get; } = [];

    public UpdateCandidate? Requested { get; private set; }

    /// <summary>Makes a candidate from a synthetic manifest. The signature check accepts any signature.</summary>
    /// <param name="version">The release version.</param>
    /// <param name="apkSize">The APK size in bytes.</param>
    /// <param name="notes">The release notes.</param>
    public static UpdateCandidate Candidate(string version = "1.2.0", long apkSize = 12_345_678, string notes = "Synthetic notes.")
    {
        ManifestFields fields = new(version, 12, 3) { ApkSize = apkSize };
        UpdateManifest manifest = UpdateManifest.Read(MetadataFixtures.Manifest(fields), new byte[64], s_trust, new AcceptingVerifier()).Value!;
        ReleaseAsset apk = new(manifest.ApkName, manifest.ApkSize, IsUploaded: true, "sha256:" + manifest.ApkSha256, new Uri("https://github.com/" + MetadataFixtures.Repository + "/releases/download/" + manifest.Tag + "/" + manifest.ApkName));
        return new UpdateCandidate(manifest, apk) { Notes = notes };
    }

    /// <summary>Makes the state after a fresh check that offers a candidate.</summary>
    /// <param name="candidate">The candidate.</param>
    public static UpdateSnapshot Offered(UpdateCandidate candidate)
    {
        byte[] ledger = MetadataFixtures.Envelope(MetadataFixtures.Ledger(new LedgerFields(1, TestWorkspace.T0)), new byte[64]);
        UpdateStatus status = new()
        {
            Outcome = UpdateCheckOutcome.Completed,
            Revocation = RevocationState.Fresh,
            Ledger = RevocationLedger.Read(ledger, s_trust, new AcceptingVerifier()).Value,
            Candidate = candidate,
        };
        return new UpdateSnapshot { Status = status };
    }

    public Task<UpdateStatus> CheckAsync(UpdateCheckTrigger trigger, CancellationToken cancellationToken)
    {
        Calls.Add("Check:" + trigger);
        return Task.FromResult(Snapshot.Status ?? new UpdateStatus());
    }

    public Task DismissBannerAsync(CancellationToken cancellationToken)
    {
        Calls.Add("Dismiss");
        Snapshot = Snapshot with { Preferences = Snapshot.Preferences with { DismissedVersion = Snapshot.Candidate?.Manifest.Version.ToString() } };
        return Task.CompletedTask;
    }

    public Task SetNotificationsAsync(bool enabled, CancellationToken cancellationToken)
    {
        Calls.Add("Notifications:" + enabled);
        Snapshot = Snapshot with { Preferences = Snapshot.Preferences with { NotificationsEnabled = enabled } };
        return Task.CompletedTask;
    }

    /// <summary>Gets or sets the result of the next Install.</summary>
    public InstallFailure InstallResult { get; set; }

    public Task<InstallFailure> InstallAsync(CancellationToken cancellationToken)
    {
        Calls.Add("Install");
        Snapshot = Snapshot with
        {
            Install = InstallResult == InstallFailure.None ? InstallPhase.HandedOff : InstallPhase.Idle,
            InstallFailure = InstallResult,
        };
        return Task.FromResult(InstallResult);
    }

    public void OpenInstallSettings()
    {
        Calls.Add("InstallSettings");
    }

    public Task<bool> RequestDownloadAsync(UpdateCandidate chosen, CancellationToken cancellationToken)
    {
        Calls.Add("Download");
        Requested = chosen;
        Snapshot = Snapshot with { Phase = UpdatePhase.Waiting, Failure = DownloadFailure.None };
        return Task.FromResult(true);
    }

    public Task CancelDownloadAsync(CancellationToken cancellationToken)
    {
        Calls.Add("Cancel");
        Snapshot = Snapshot with { Phase = UpdatePhase.Idle, Progress = null, Download = null };
        return Task.CompletedTask;
    }

    private sealed class AcceptingVerifier : IMetadataSignatureVerifier
    {
        public bool Verify(ReadOnlySpan<byte> publicKey, ReadOnlySpan<byte> message, ReadOnlySpan<byte> signature)
        {
            return true;
        }
    }
}

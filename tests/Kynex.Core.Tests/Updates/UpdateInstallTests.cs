using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;
using Xunit;

namespace Kynex.Core.Tests.Updates;

/// <summary>
/// AC-043, AC-048, AC-049 and UPD-F04 to UPD-F08: Kynex hands a pending APK to the Android installer only when no
/// workout is open, a fresh check online still offers the release, the file and the APK agree with the signed manifest,
/// the free space is sufficient and Android allows Kynex to install apps.
/// </summary>
public sealed class UpdateInstallTests : IDisposable
{
    private readonly UpdateCenterHarness _h = new();

    public void Dispose()
    {
        _h.Dispose();
    }

    [Fact]
    public async Task AReadyApkGoesToTheInstallerAfterAFreshCheckAsync()
    {
        UpdateManifest manifest = await ReadyAsync();
        int ledgerRequests = _h.Releases.LedgerRequests;

        InstallFailure failure = await _h.Center.InstallAsync(CancellationToken.None);

        Assert.Equal(InstallFailure.None, failure);
        Assert.Equal(1, _h.Installer.Handoffs);
        Assert.True(_h.Releases.LedgerRequests > ledgerRequests);
        Assert.Equal(InstallPhase.HandedOff, _h.Center.Snapshot.Install);
        Assert.Equal(InstallFailure.None, _h.Center.Snapshot.InstallFailure);
        Assert.Equal([manifest.Tag], _h.Listener.HandedOff);
        Assert.Empty(_h.Listener.InstallFailed);
    }

    [Fact]
    public async Task WithNoReadyApkInstallDoesNothingAsync()
    {
        _h.Publish();
        _ = await _h.Center.CheckAsync(UpdateCheckTrigger.Manual, CancellationToken.None);

        Assert.Equal(InstallFailure.NotReady, await _h.Center.InstallAsync(CancellationToken.None));

        Assert.Equal(0, _h.Installer.Handoffs);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    public async Task AnOpenWorkoutNeverLaunchesTheInstallerAsync(int openFromCall)
    {
        _ = await ReadyAsync();
        _h.Workouts.OpenFromCall = openFromCall;

        InstallFailure failure = await _h.Center.InstallAsync(CancellationToken.None);

        Assert.Equal(InstallFailure.WorkoutOpen, failure);
        Assert.Equal(0, _h.Installer.Handoffs);
        Assert.True(_h.Center.Snapshot.Download!.IsVerified);
        Assert.Equal(UpdatePhase.Ready, _h.Center.Snapshot.Phase);
        Assert.Equal(InstallPhase.Idle, _h.Center.Snapshot.Install);
        Assert.Equal(InstallFailure.WorkoutOpen, _h.Center.Snapshot.InstallFailure);
        Assert.Equal(InstallFailure.WorkoutOpen, Assert.Single(_h.Listener.InstallFailed).Reason);
    }

    [Fact]
    public async Task AfterTheWorkoutEndsTheUserCanInstallAsync()
    {
        _ = await ReadyAsync();
        _h.Workouts.IsOpen = true;
        _ = await _h.Center.InstallAsync(CancellationToken.None);
        _h.Workouts.IsOpen = false;

        Assert.Equal(InstallFailure.None, await _h.Center.InstallAsync(CancellationToken.None));

        Assert.Equal(1, _h.Installer.Handoffs);
    }

    [Fact]
    public async Task AStaleLedgerRefusesTheInstallationAsync()
    {
        _ = await ReadyAsync();
        _h.Releases.LiveLedger = _h.Signer.SignedEnvelope(new LedgerFields(2, UpdateCenterHarness.Start.AddDays(-31)));

        Assert.Equal(InstallFailure.RevocationNotFresh, await _h.Center.InstallAsync(CancellationToken.None));

        Assert.Equal(0, _h.Installer.Handoffs);
    }

    [Fact]
    public async Task AnOfflineCheckRefusesTheInstallationAsync()
    {
        _ = await ReadyAsync();
        _h.Releases.LedgerFailure = RetryCategory.Offline;
        _h.Releases.ListFailure = RetryCategory.Offline;

        InstallFailure failure = await _h.Center.InstallAsync(CancellationToken.None);

        Assert.True(failure is InstallFailure.CheckFailed or InstallFailure.RevocationNotFresh, failure.ToString());
        Assert.Equal(0, _h.Installer.Handoffs);
    }

    [Fact]
    public async Task ARevokedReleaseIsRemovedAndNotInstalledAsync()
    {
        _ = await ReadyAsync();
        _h.Releases.LiveLedger = _h.Signer.SignedEnvelope(new LedgerFields(2, UpdateCenterHarness.Start) { Versions = ["1.2.0"] });

        InstallFailure failure = await _h.Center.InstallAsync(CancellationToken.None);

        Assert.Equal(InstallFailure.NoCandidate, failure);
        Assert.Equal(0, _h.Installer.Handoffs);
        Assert.Null(_h.Downloads.Verified);
        Assert.Null(_h.Center.Snapshot.Download);
    }

    [Fact]
    public async Task ANewerReleaseRefusesTheOldApkAsync()
    {
        _ = await ReadyAsync();
        _h.Publish("1.3.0", 13, 4);

        Assert.Equal(InstallFailure.CandidateChanged, await _h.Center.InstallAsync(CancellationToken.None));

        Assert.Equal(0, _h.Installer.Handoffs);
    }

    [Fact]
    public async Task AChangedFileIsRemovedAndNotInstalledAsync()
    {
        _ = await ReadyAsync();
        byte[] altered = (byte[])_h.Apk.Clone();
        altered[100] ^= 0xff;
        _h.Downloads.SeedVerified(altered);

        Assert.Equal(InstallFailure.FileChanged, await _h.Center.InstallAsync(CancellationToken.None));

        Assert.Equal(0, _h.Installer.Handoffs);
        Assert.Null(_h.Downloads.Verified);
        Assert.Null(_h.Center.Snapshot.Download);
        Assert.Equal(UpdatePhase.Idle, _h.Center.Snapshot.Phase);
        Assert.Contains(_h.Listener.CleanedUp, static entry => entry.Reason == CleanupReason.Altered);
    }

    public static TheoryData<string, InstallFailure> ApkMismatches => new()
    {
        { "unreadable", InstallFailure.ApkUnreadable },
        { "package", InstallFailure.PackageMismatch },
        { "versionCode", InstallFailure.VersionMismatch },
        { "versionName", InstallFailure.VersionMismatch },
        { "minSdk", InstallFailure.VersionMismatch },
        { "signer", InstallFailure.SignerMismatch },
        { "twoSigners", InstallFailure.SignerMismatch },
    };

    [Theory]
    [MemberData(nameof(ApkMismatches))]
    public async Task AnApkThatDoesNotAgreeWithTheManifestIsNotInstalledAsync(string change, InstallFailure expected)
    {
        UpdateManifest manifest = await ReadyAsync();
        ApkFacts facts = ApkFactsFixtures.Of(manifest);
        _h.Inspector.Facts = change switch
        {
            "unreadable" => null,
            "package" => facts with { PackageName = manifest.ApplicationId + ".other" },
            "versionCode" => facts with { VersionCode = manifest.VersionCode + 1 },
            "versionName" => facts with { VersionName = "9.9.9" },
            "minSdk" => facts with { MinSdk = manifest.MinSdk + 1 },
            "signer" => facts with { SignerSha256 = ApkFactsFixtures.OtherCertificate },
            "twoSigners" => facts with { SignerSha256 = [manifest.SigningCertificateSha256, .. ApkFactsFixtures.OtherCertificate] },
            _ => facts,
        };

        Assert.Equal(expected, await _h.Center.InstallAsync(CancellationToken.None));

        Assert.Equal(0, _h.Installer.Handoffs);
        Assert.Equal(expected, Assert.Single(_h.Listener.InstallFailed).Reason);
        Assert.Null(_h.Downloads.Verified);
        Assert.Null(_h.Center.Snapshot.Download);
        Assert.Equal(UpdatePhase.Idle, _h.Center.Snapshot.Phase);
        Assert.Contains(_h.Listener.CleanedUp, static entry => entry.Reason == CleanupReason.Rejected);
    }

    [Fact]
    public async Task AnInstalledVersionCodeThatIsNotLowerRemovesTheApkAsync()
    {
        _ = await ReadyAsync();
        _h.Installed = ReleaseFixtures.Installed("1.2.0", 12);

        InstallFailure failure = await _h.Center.InstallAsync(CancellationToken.None);

        Assert.NotEqual(InstallFailure.None, failure);
        Assert.Equal(0, _h.Installer.Handoffs);
        Assert.Null(_h.Downloads.Verified);
    }

    [Fact]
    public async Task TooLittleFreeSpaceForTheApkAndTheSnapshotRefusesTheInstallationAsync()
    {
        UpdateManifest manifest = await ReadyAsync();
        _h.Downloads.FreeBytes = manifest.ApkSize + _h.MigrationBytes - 1;

        Assert.Equal(InstallFailure.LowStorage, await _h.Center.InstallAsync(CancellationToken.None));

        Assert.Equal(0, _h.Installer.Handoffs);
        Assert.True(_h.Center.Snapshot.Download!.IsVerified);

        _h.Downloads.FreeBytes = manifest.ApkSize + _h.MigrationBytes;
        Assert.Equal(InstallFailure.None, await _h.Center.InstallAsync(CancellationToken.None));
    }

    [Fact]
    public async Task ADeniedInstallPermissionKeepsTheApkAndOffersTheSettingsAsync()
    {
        _ = await ReadyAsync();
        _h.Installer.CanRequestInstalls = false;

        Assert.Equal(InstallFailure.PermissionNeeded, await _h.Center.InstallAsync(CancellationToken.None));

        Assert.Equal(0, _h.Installer.Handoffs);
        Assert.Equal(0, _h.Installer.SettingsOpened);
        Assert.True(_h.Center.Snapshot.Download!.IsVerified);
        Assert.Equal(UpdatePhase.Ready, _h.Center.Snapshot.Phase);
        Assert.Equal(InstallFailure.PermissionNeeded, _h.Center.Snapshot.InstallFailure);

        _h.Center.OpenInstallSettings();
        Assert.Equal(1, _h.Installer.SettingsOpened);

        _h.Installer.CanRequestInstalls = true;
        Assert.Equal(InstallFailure.None, await _h.Center.InstallAsync(CancellationToken.None));
        Assert.Equal(1, _h.Installer.Handoffs);
    }

    [Theory]
    [InlineData(InstallerOutcome.Cancelled, InstallFailure.Cancelled)]
    [InlineData(InstallerOutcome.Failed, InstallFailure.InstallerFailed)]
    public async Task ACancelOrAFailureOfTheInstallerKeepsTheApkAsync(InstallerOutcome outcome, InstallFailure expected)
    {
        _ = await ReadyAsync();
        _ = await _h.Center.InstallAsync(CancellationToken.None);

        _h.Center.OnInstallerFinished(outcome);

        Assert.Equal(InstallPhase.Idle, _h.Center.Snapshot.Install);
        Assert.Equal(expected, _h.Center.Snapshot.InstallFailure);
        Assert.True(_h.Center.Snapshot.Download!.IsVerified);
        Assert.Equal(UpdatePhase.Ready, _h.Center.Snapshot.Phase);
        Assert.Equal(expected, Assert.Single(_h.Listener.InstallFailed).Reason);
    }

    [Fact]
    public async Task AWorkoutThatOpensAfterTheHandoffStopsTheConfirmationAsync()
    {
        _ = await ReadyAsync();
        _ = await _h.Center.InstallAsync(CancellationToken.None);
        _h.Workouts.IsOpen = true;

        Assert.False(await _h.Center.MayConfirmInstallAsync(CancellationToken.None));

        Assert.Equal(InstallPhase.Idle, _h.Center.Snapshot.Install);
        Assert.Equal(InstallFailure.WorkoutOpen, _h.Center.Snapshot.InstallFailure);
        Assert.True(_h.Center.Snapshot.Download!.IsVerified);
        Assert.Equal(InstallFailure.WorkoutOpen, Assert.Single(_h.Listener.InstallFailed).Reason);
    }

    [Theory]
    [InlineData(InstallerOutcome.Cancelled)]
    [InlineData(InstallerOutcome.Failed)]
    public async Task TheAbortOfAnAbandonedSessionKeepsTheWorkoutReasonAsync(InstallerOutcome outcome)
    {
        _ = await ReadyAsync();
        _ = await _h.Center.InstallAsync(CancellationToken.None);
        _h.Workouts.IsOpen = true;
        _ = await _h.Center.MayConfirmInstallAsync(CancellationToken.None);

        _h.Center.OnInstallerFinished(outcome);

        Assert.Equal(InstallFailure.WorkoutOpen, _h.Center.Snapshot.InstallFailure);
        Assert.Equal(InstallFailure.WorkoutOpen, Assert.Single(_h.Listener.InstallFailed).Reason);
    }

    [Fact]
    public async Task AnInstallerAnswerWithNoHandoffChangesNothingAsync()
    {
        _ = await ReadyAsync();

        _h.Center.OnInstallerFinished(InstallerOutcome.Cancelled);

        Assert.Equal(InstallPhase.Idle, _h.Center.Snapshot.Install);
        Assert.Equal(InstallFailure.None, _h.Center.Snapshot.InstallFailure);
        Assert.Empty(_h.Listener.InstallFailed);
    }

    [Fact]
    public async Task WithNoOpenWorkoutTheConfirmationOpensAsync()
    {
        _ = await ReadyAsync();
        _ = await _h.Center.InstallAsync(CancellationToken.None);

        Assert.True(await _h.Center.MayConfirmInstallAsync(CancellationToken.None));

        Assert.Equal(InstallPhase.HandedOff, _h.Center.Snapshot.Install);
        Assert.Empty(_h.Listener.InstallFailed);
    }

    [Fact]
    public async Task WithNoInstallPortsTheConfirmationDoesNotOpenAsync()
    {
        _ = await ReadyAsync();
        _ = await _h.Center.InstallAsync(CancellationToken.None);
        _h.Center.Installation = null;

        Assert.False(await _h.Center.MayConfirmInstallAsync(CancellationToken.None));
    }

    [Fact]
    public async Task AnInstallerThatDoesNotAcceptTheFileReportsAFailureAsync()
    {
        _ = await ReadyAsync();
        _h.Installer.Accepts = false;

        Assert.Equal(InstallFailure.InstallerFailed, await _h.Center.InstallAsync(CancellationToken.None));

        Assert.Equal(InstallPhase.Idle, _h.Center.Snapshot.Install);
        Assert.True(_h.Center.Snapshot.Download!.IsVerified);
    }

    [Fact]
    public async Task TheCheckShowsWhileTheGuardRunsAsync()
    {
        _ = await ReadyAsync();
        InstallPhase seen = InstallPhase.Idle;
        _h.Installer.OnHandoff = () => seen = _h.Center.Snapshot.Install;

        _ = await _h.Center.InstallAsync(CancellationToken.None);

        Assert.Equal(InstallPhase.Checking, seen);
    }

    [Fact]
    public async Task ANewDownloadRequestClearsTheLastInstallFailureAsync()
    {
        UpdateManifest manifest = await ReadyAsync();
        _h.Inspector.Facts = ApkFactsFixtures.Of(manifest) with { SignerSha256 = ApkFactsFixtures.OtherCertificate };
        _ = await _h.Center.InstallAsync(CancellationToken.None);
        Assert.Equal(InstallFailure.SignerMismatch, _h.Center.Snapshot.InstallFailure);

        _ = await _h.Center.RequestDownloadAsync(_h.Center.Snapshot.Candidate!, CancellationToken.None);

        Assert.Equal(InstallFailure.None, _h.Center.Snapshot.InstallFailure);
    }

    [Fact]
    public async Task WithNoInstallPortsTheCenterDoesNotInstallAsync()
    {
        _ = await ReadyAsync();
        _h.Center.Installation = null;

        Assert.Equal(InstallFailure.NotAvailable, await _h.Center.InstallAsync(CancellationToken.None));
        Assert.Equal(0, _h.Installer.Handoffs);
    }

    private async Task<UpdateManifest> ReadyAsync()
    {
        _h.Publish();
        UpdateStatus status = await _h.Center.CheckAsync(UpdateCheckTrigger.Manual, CancellationToken.None).ConfigureAwait(false);
        UpdateManifest manifest = status.Candidate!.Manifest;
        _ = await _h.Center.RequestDownloadAsync(status.Candidate, CancellationToken.None).ConfigureAwait(false);
        DownloadResult? result = await _h.Center.RunTransferAsync(CancellationToken.None).ConfigureAwait(false);
        Assert.Equal(DownloadOutcome.Ready, result!.Outcome);
        _h.Inspector.Facts = ApkFactsFixtures.Of(manifest);
        return manifest;
    }
}

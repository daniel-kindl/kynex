using System;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Tests.Updates;

namespace Kynex.Core.Tests.Updates;

/// <summary>An update center on fakes: a release source with a synthetic APK, a memory download store and recorded delays.</summary>
internal sealed class UpdateCenterHarness : IDisposable
{
    public static readonly DateTimeOffset Start = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    private readonly UpdateTrust _trust;
    private readonly MemoryUpdateStateStore _state = new();
    private UpdateChecker? _checker;
    private UpdateDownloader? _downloader;

    public UpdateCenterHarness(UpdateTrust? trust = null)
    {
        Releases = new FakeReleaseSource(Signer)
        {
            LiveLedger = Signer.SignedEnvelope(new LedgerFields(1, Start.AddDays(-1))),
        };
        Apks = new FakeApkSource(Apk);
        _trust = trust ?? Signer.Trust;
        Center = Create();
    }

    public FakeMetadataSigner Signer { get; } = new();

    public byte[] Apk { get; } = SyntheticApk.Bytes(200_000);

    public FakeReleaseSource Releases { get; }

    public FakeApkSource Apks { get; }

    public MemoryDownloadStore Downloads { get; } = new();

    public MemoryPreferencesStore Preferences { get; } = new();

    public FakeTransferScheduler Scheduler { get; } = new();

    public FakeUpdateNotifier Notifier { get; } = new();

    public RecordingDownloadListener Listener { get; } = new();

    public ManualTimeProvider Time { get; } = new(Start);

    public FakeOpenWorkoutProbe Workouts { get; } = new();

    public FakeApkInspector Inspector { get; } = new();

    public FakePackageInstaller Installer { get; } = new();

    public long MigrationBytes { get; set; } = 1_000_000;

    public InstalledRelease Installed { get; set; } = ReleaseFixtures.Installed("1.0.0", 10);

    public UpdateCenter Center { get; private set; }

    public void Publish(string version = "1.2.0", int versionCode = 12, long sequence = 3, byte[]? apk = null)
    {
        Releases.Publish(version, versionCode, sequence, notes: "Synthetic notes for " + version + ".", apk: apk ?? Apk);
    }

    public UpdateCenter Restart()
    {
        Center.Dispose();
        Center = Create();
        return Center;
    }

    public void Dispose()
    {
        Center.Dispose();
        _checker?.Dispose();
        _downloader?.Dispose();
    }

    private UpdateCenter Create()
    {
        _checker = new UpdateChecker(_trust, Releases, _state, Signer, Time, new RecordingUpdateListener(), () => 0);
        _downloader = new UpdateDownloader(Apks, Downloads, Time, Listener, () => 1, (_, _) => Task.CompletedTask);
        return new UpdateCenter(_checker, _downloader, Preferences, Scheduler, Notifier, Listener, _ => Task.FromResult(Installed))
        {
            Installation = new InstallPorts(Workouts, Inspector, Installer, () => MigrationBytes),
        };
    }
}

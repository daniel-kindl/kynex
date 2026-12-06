using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Kynex.Core.Updates;
using Kynex.Infrastructure.Updates;
using Kynex.Tests.Updates;

namespace Kynex.Infrastructure.Tests.Updates;

/// <summary>
/// An update center on the real adapters: the GitHub sources on a fake GitHub, the SQLite update state, the file stores
/// and the log. Each run makes new adapters on the same files, as a process restart does. All data is synthetic.
/// </summary>
internal sealed class DownloadRig : IDisposable
{
    public static readonly DateTimeOffset Start = new(2026, 12, 5, 12, 0, 0, TimeSpan.Zero);

    private readonly TemporaryDatabase _database = new();
    private readonly ManualTimeProvider _time = new(Start);
    private readonly InstalledRelease _installed = new(ReleaseVersion.Parse("1.0.0")!, 10, 36, ["arm64-v8a"]);

    public DownloadRig()
    {
        GitHub.Publish(Signer, "1.2.0", 12, 2, new LedgerFields(1, Start.AddDays(-3)), Apk);
        GitHub.LiveLedger = Signer.SignedEnvelope(new LedgerFields(2, Start.AddHours(-2)));
    }

    public Ed25519TestSigner Signer { get; } = new();

    public FakeGitHub GitHub { get; } = new();

    public byte[] Apk { get; } = SyntheticApk.Bytes(300_000, seed: 5);

    public CollectingLogger<UpdateDownloadLog> Logger { get; } = new();

    public string Folder { get; } = Directory.CreateTempSubdirectory("kynex-download-").FullName;

    public string Downloads => Path.Combine(Folder, "updates");

    public string LogText => string.Join('\n', Logger.Entries.Select(entry => entry.AllText));

    public void BreakFirstApkBodyAfter(int bytes)
    {
        bool broken = false;
        GitHub.Override = request =>
        {
            if (broken || !ApkRequests.IsAsset(request))
            {
                return null;
            }

            broken = true;
            return BreakingApkStream.Response(Apk, bytes);
        };
    }

    public async Task<T> RunAsync<T>(Func<UpdateCenter, Task<T>> work)
    {
        ArgumentNullException.ThrowIfNull(work);
        using GitHubReleaseSource releases = new(GitHub, Signer.Trust, _time);
        using GitHubApkSource apks = new(GitHub, Signer.Trust, _time);
        UpdateDownloadLog log = new(Logger);
        using UpdateChecker checker = new(Signer.Trust, releases, SqliteUpdateStateStore.Open(_database.Path), new Ed25519MetadataVerifier(), _time, new UpdateCheckLog(new CollectingLogger<UpdateCheckLog>()));
        using UpdateDownloader downloader = new(apks, new FileUpdateDownloadStore(Downloads), _time, log, () => 1, (_, _) => Task.CompletedTask);
        using UpdateCenter center = new(checker, downloader, new FileUpdatePreferencesStore(Path.Combine(Folder, "update-preferences.json")), new QuietTransferScheduler(), new QuietUpdateNotifier(), log, _ => Task.FromResult(_installed));
        return await work(center).ConfigureAwait(false);
    }

    public void Dispose()
    {
        GitHub.Dispose();
        _database.Dispose();
        Directory.Delete(Folder, recursive: true);
    }
}

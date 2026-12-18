using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.Updates;

namespace Kynex.Core.Tests.Updates;

internal sealed class UpdaterHarness : IDisposable
{
    private readonly string _directory = Path.Combine(Path.GetTempPath(), "kynex-update-tests", Guid.NewGuid().ToString("N"));

    public UpdaterHarness()
    {
        _ = Directory.CreateDirectory(_directory);
        Device = new FakeUpdateDevice(Path.Combine(_directory, "kynex-update.apk"));
        Updater = new Updater(Feed, Downloader, Device, Workouts);
    }

    public FakeReleaseFeed Feed { get; } = new();

    public FakeApkDownloader Downloader { get; } = new();

    public FakeUpdateDevice Device { get; }

    public FakeWorkoutProbe Workouts { get; } = new();

    public Updater Updater { get; }

    public async Task OfferAsync(string tag)
    {
        Feed.Latest = UpdateFixtures.Release(tag);
        await Updater.CheckAsync(CancellationToken.None).ConfigureAwait(false);
    }

    public void Dispose()
    {
        Directory.Delete(_directory, recursive: true);
    }
}

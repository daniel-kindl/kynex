using System;
using System.IO;
using Kynex.Core.Training;
using Kynex.Core.Updates;

namespace Kynex.App.Tests.Support;

/// <summary>The fake GitHub, download and device of the updater in the app tests. The updater checks the real store for an open workout.</summary>
/// <param name="directory">The folder of the downloaded APK.</param>
internal sealed class TestUpdates(string directory)
{
    public FakeReleaseFeed Feed { get; } = new();

    public FakeApkDownloader Downloader { get; } = new();

    public FakeUpdateDevice Device { get; } = new(Path.Combine(directory, "kynex-update.apk"));

    public Updater Create(WorkoutSessionCommands sessions)
    {
        ArgumentNullException.ThrowIfNull(sessions);
        return new Updater(Feed, Downloader, Device, new SessionWorkoutProbe(sessions));
    }
}

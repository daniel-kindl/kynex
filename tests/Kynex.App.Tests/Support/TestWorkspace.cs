using System;
using System.Globalization;
using System.IO;
using System.Threading;
using Kynex.App.Formatting;
using Kynex.App.Screens;
using Kynex.App.Text;
using Kynex.Core.HeartRate;
using Kynex.Core.Recording;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Microsoft.Extensions.Logging.Abstractions;
using Xunit;

namespace Kynex.App.Tests.Support;

/// <summary>
/// A temporary SQLite store and the app services on it. <see cref="Restart"/> opens the store again, as a new
/// process does after the app ends.
/// </summary>
internal sealed class TestWorkspace : IDisposable
{
    public static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    private HeartRateCapture? _capture;
    private WorkoutRecording? _recording;

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "kynex-app-tests", Guid.NewGuid().ToString("N"));

    public TestWorkspace()
    {
        _ = Directory.CreateDirectory(_directory);
        StoreFile.WriteBlank(StorePath);
        HeartRateSource = new FakeHeartRateSource(Clock);
        BackupKit = new TestBackup(Path.Combine(_directory, "backup-work"));
        Updates = new TestUpdates(_directory);
        Services = Open();
    }

    public ManualTimeProvider Clock { get; } = new(T0);

    public string StorePath => Path.Combine(_directory, "kynex.db");

    public FakeHeartRateSource HeartRateSource { get; }

    public FakePermission Permission { get; } = new();

    public FakeNotificationController Notifications { get; } = new();

    public FakeScreenWake Screen { get; } = new();

    public RecordingTimerCues Cues { get; } = new();

    public HeartRateStore HeartRateStore { get; private set; } = null!;

    public FailingSessionRepository Sessions { get; private set; } = null!;

    public SqliteWorkoutStore Store { get; private set; } = null!;

    public AppServices Services { get; private set; }

    public TestBackup BackupKit { get; }

    public TestUpdates Updates { get; }

    /// <summary>Gets or sets a value indicating whether the services have an updater after the next <see cref="Restart"/>.</summary>
    public bool HasUpdater { get; set; } = true;

    /// <summary>Gets or sets the version that the services report after the next <see cref="Restart"/>.</summary>
    public string Version { get; set; } = string.Empty;

    public static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static Guid Squat => BuiltInIds.Of("back-squat");

    public static Guid Bench => BuiltInIds.Of("bench-press");

    public static Guid PullUp => BuiltInIds.Of("pull-up");

    public void Restart()
    {
        _recording?.WhenIdleAsync(CancellationToken.None).GetAwaiter().GetResult();
        _capture?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        Services = Open();
    }

    /// <summary>Shows the Settings tab, as a tap on its item of the bottom navigation does.</summary>
    /// <param name="navigator">The navigation.</param>
    /// <returns>A task that completes when Settings has its data.</returns>
    public static System.Threading.Tasks.Task ShowSettingsTabAsync(Navigator navigator)
    {
        return navigator.ShowTabAsync(Tab.Settings);
    }

    public ScreenContext Context(Navigator navigator, ITextSource? text = null)
    {
        return new ScreenContext(Services, navigator, new ValueFormatter(text ?? new FakeText(), CultureInfo.GetCultureInfo("en-US")));
    }

    /// <summary>
    /// Waits for the recording syncs that a change started in the background, so that none opens
    /// the store while the folder goes.
    /// </summary>
    public void Dispose()
    {
        _recording?.WhenIdleAsync(CancellationToken.None).GetAwaiter().GetResult();
        _recording?.Dispose();
        _capture?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        StoreFile.ClearPool(StorePath);
        Directory.Delete(_directory, recursive: true);
    }

    private AppServices Open()
    {
        SqliteWorkoutStore store = SqliteWorkoutStore.Open(StorePath, NullLogger<SqliteWorkoutStore>.Instance);
        Store = store;
        HeartRateStore = new HeartRateStore(store);
        Sessions = new FailingSessionRepository(store);
        _capture = new HeartRateCapture(HeartRateSource, HeartRateStore, Clock, new RecordingCaptureListener());
        _recording?.Dispose();
        WorkoutSessionCommands sessions = new(Sessions, Clock);
        _recording = new WorkoutRecording(sessions, _capture, Notifications, Screen);
        return new AppServices(
            sessions,
            new RoutineCommands(Sessions),
            new ExerciseCatalogCommands(store),
            new TrainingSettingsCommands(Sessions),
            new TimedSetCommands(Sessions),
            _capture,
            _recording,
            Permission,
            Clock)
        {
            Backup = BackupKit.Create(store, Clock),
            Version = Version,
            TimerCues = Cues,
            Updates = HasUpdater ? Updates.Create(sessions) : null,
        };
    }
}

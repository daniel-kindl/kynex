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
    private HealthConnectServices? _healthConnect;

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "kynex-app-tests", Guid.NewGuid().ToString("N"));

    public TestWorkspace(bool updates = false)
    {
        Updates = updates ? new FakeUpdateCenter() : null;
        _ = Directory.CreateDirectory(_directory);
        HeartRateSource = new FakeHeartRateSource(Clock);
        BackupKit = new TestBackup(Path.Combine(_directory, "backup-work"));
        Services = Open();
    }

    public ManualTimeProvider Clock { get; } = new(T0);

    public string StorePath => Path.Combine(_directory, "kynex.db");

    public FakeHeartRateSource HeartRateSource { get; }

    public FakePermission Permission { get; } = new();

    public FakeUpdateCenter? Updates { get; }

    public FakeNotificationController Notifications { get; } = new();

    public ReminderFakes Reminders { get; } = new();

    public HeartRateStore HeartRateStore { get; private set; } = null!;

    public FailingSessionRepository Sessions { get; private set; } = null!;

    public SqliteWorkoutStore Store { get; private set; } = null!;

    public AppServices Services { get; private set; }

    public TestBackup BackupKit { get; }

    public static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static Guid Squat => BuiltInIds.Of("back-squat");

    public static Guid Bench => BuiltInIds.Of("bench-press");

    public static Guid PullUp => BuiltInIds.Of("pull-up");

    /// <summary>Opens the services again with Health Connect, as the app does on a phone that has it.</summary>
    /// <param name="healthConnect">The Health Connect services.</param>
    public void UseHealthConnect(HealthConnectServices healthConnect)
    {
        _healthConnect = healthConnect;
        Restart();
    }

    public void Restart()
    {
        Services.Reminders.WhenIdleAsync(CancellationToken.None).GetAwaiter().GetResult();
        _recording?.WhenIdleAsync(CancellationToken.None).GetAwaiter().GetResult();
        _capture?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        Services = Open();
    }

    public ScreenContext Context(Navigator navigator, ITextSource? text = null)
    {
        return new ScreenContext(Services, navigator, new ValueFormatter(text ?? new FakeText(), CultureInfo.GetCultureInfo("en-US")));
    }

    /// <summary>
    /// Waits for the reminder checks and the recording syncs that a change started in the background, so that none opens
    /// the store while the folder goes.
    /// </summary>
    public void Dispose()
    {
        Services.Reminders.WhenIdleAsync(CancellationToken.None).GetAwaiter().GetResult();
        _recording?.WhenIdleAsync(CancellationToken.None).GetAwaiter().GetResult();
        _recording?.Dispose();
        _capture?.DisposeAsync().AsTask().GetAwaiter().GetResult();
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
        _recording = new WorkoutRecording(sessions, _capture, Notifications);
        ReminderServices reminders = Reminders.Create(Sessions, Clock);
        return new AppServices(
            sessions,
            new RoutineCommands(Sessions),
            new ExerciseCatalogCommands(store),
            new TrainingSettingsCommands(store),
            _capture,
            _recording,
            reminders.Schedule,
            reminders.Coordinator,
            Reminders.Access,
            Permission,
            Clock)
        {
            Updates = Updates,
            HealthConnect = _healthConnect,
            Backup = BackupKit.Create(store, Clock),
        };
    }
}

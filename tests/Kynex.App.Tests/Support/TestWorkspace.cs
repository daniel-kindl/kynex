using System;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Kynex.App.Formatting;
using Kynex.App.Screens;
using Kynex.Core.HeartRate;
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

    private readonly string _directory = Path.Combine(Path.GetTempPath(), "kynex-app-tests", Guid.NewGuid().ToString("N"));

    public TestWorkspace()
    {
        _ = Directory.CreateDirectory(_directory);
        HeartRateSource = new FakeHeartRateSource(Clock);
        Services = Open();
    }

    public ManualTimeProvider Clock { get; } = new(T0);

    public FakeHeartRateSource HeartRateSource { get; }

    public FakePermission Permission { get; } = new();

    public HeartRateStore HeartRateStore { get; private set; } = null!;

    public FailingSessionRepository Sessions { get; private set; } = null!;

    public AppServices Services { get; private set; }

    public static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static Guid Squat => Exercise("back-squat");

    public static Guid Bench => Exercise("bench-press");

    public static Guid PullUp => Exercise("pull-up");

    public void Restart()
    {
        _capture?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        Services = Open();
    }

    public ScreenContext Context(Navigator navigator)
    {
        return new ScreenContext(Services, navigator, new ValueFormatter(new FakeText(), CultureInfo.GetCultureInfo("en-US")), TimeZoneInfo.Utc);
    }

    public async Task<Guid> FinishedWorkoutAsync(int sets)
    {
        WorkoutSessionCommands sessions = Services.Sessions;
        Guid sessionId = (await sessions.StartAsync(Cancel).ConfigureAwait(false)).Session!.Id;
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.AddActivityAsync(sessionId, activityId, Squat, Cancel).ConfigureAwait(false)).Outcome);
        for (int index = 0; index < sets; index++)
        {
            Clock.Advance(TimeSpan.FromMinutes(2));
            Assert.True(Weight.TryFromKilograms(100m, out Weight? weight));
            Assert.True(Repetitions.TryFromCount(5, out Repetitions? reps));
            Assert.True(SetMeasurement.TryCreate(MeasurementForm.WeightAndReps, weight, reps, duration: null, out SetMeasurement? measurement));
            Assert.Equal(SessionCommandOutcome.Applied, (await sessions.RecordSetAsync(sessionId, activityId, Guid.NewGuid(), measurement, Cancel).ConfigureAwait(false)).Outcome);
        }

        Assert.Equal(SessionCommandOutcome.Applied, (await sessions.CompleteAsync(sessionId, Cancel).ConfigureAwait(false)).Outcome);
        return sessionId;
    }

    public void Dispose()
    {
        _capture?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        Directory.Delete(_directory, recursive: true);
    }

    private static Guid Exercise(string key)
    {
        return BuiltInExercises.All.Single(exercise => string.Equals(exercise.BuiltInKey, key, StringComparison.Ordinal)).Id;
    }

    private AppServices Open()
    {
        SqliteWorkoutStore store = SqliteWorkoutStore.Open(Path.Combine(_directory, "kynex.db"), NullLogger<SqliteWorkoutStore>.Instance);
        HeartRateStore = new HeartRateStore(store);
        Sessions = new FailingSessionRepository(store);
        _capture = new HeartRateCapture(HeartRateSource, HeartRateStore, Clock, new RecordingCaptureListener());
        return new AppServices(
            new WorkoutSessionCommands(Sessions, Clock),
            new RoutineCommands(store),
            new ExerciseCatalogCommands(store),
            new TrainingSettingsCommands(store),
            _capture,
            Permission,
            Clock);
    }
}

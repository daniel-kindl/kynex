using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Android.Util;
using Kynex.Android.Platform;
using Kynex.App;
using Kynex.Core.Training;

namespace Kynex.Android.Smoke;

/// <summary>
/// The timer run of the smoke build (R6, R16, R24), for a check on a device by a person at the adb shell. The intent extra
/// "timerrun" starts a workout with a timed set of 15 s through the same runner, service and notification as the app. The
/// build has its own app ID, so the data never enters a real install. The run writes to logcat under the tag KynexTimer: the
/// cues, the state changes, the save and the thread of each step. It logs no workout value and no health data.
/// </summary>
internal static class TimerRun
{
    /// <summary>The intent extra that starts the run.</summary>
    public const string EXTRA = "timerrun";

    private const int TARGET_SECONDS = 15;
    private static int s_started;

    /// <summary>Starts the run once per process, after the app is ready.</summary>
    public static void Start()
    {
        if (Interlocked.Exchange(ref s_started, 1) == 0)
        {
            _ = RunAsync();
        }
    }

    private static async Task RunAsync()
    {
        try
        {
            Guid plank = BuiltInExercises.All.Single(static exercise => string.Equals(exercise.BuiltInKey, "plank", StringComparison.Ordinal)).Id;
            AppServices services = AppHost.Services;
            SessionCommandResult started = await services.Sessions.StartAsync(CancellationToken.None).ConfigureAwait(true);
            Guid sessionId = started.Session!.Id;
            Guid activityId = Guid.CreateVersion7();
            _ = await services.Sessions.AddActivityAsync(sessionId, activityId, plank, CancellationToken.None).ConfigureAwait(true);
            await AppHost.Recording!.WhenIdleAsync(CancellationToken.None).ConfigureAwait(true);
            _ = Log.Debug(AndroidTimerCues.TAG, "run workout open");
            _ = Duration.TryFromSeconds(TARGET_SECONDS, out Duration? target);
            _ = SetMeasurement.TryCreate(MeasurementForm.Duration, weight: null, repetitions: null, target, out SetMeasurement? template);
            services.Pulse.StatusChanged += static (_, _) => _ = Log.Debug(AndroidTimerCues.TAG, $"status {AppHost.Services.Pulse.Status.Kind} thread={(global::Android.OS.Looper.MyLooper() == global::Android.OS.Looper.MainLooper ? "main" : "other")}");
            bool begun = await services.TimedRunner.StartAsync(new TimedSetMarker(sessionId, activityId, 1), plank, target!, template!, isWarmup: false, static () => true).ConfigureAwait(true);
            _ = Log.Debug(AndroidTimerCues.TAG, $"run started={begun} target={TARGET_SECONDS}s");
            await WaitForSaveAsync(services, sessionId).ConfigureAwait(true);
        }
        catch (Exception exception) when (exception is InvalidOperationException or WorkoutStoreException or NullReferenceException)
        {
            _ = Log.Error(AndroidTimerCues.TAG, $"run failed {exception.GetType().Name}");
        }
    }

    private static async Task WaitForSaveAsync(AppServices services, Guid sessionId)
    {
        for (int second = 0; second < 90; second++)
        {
            await Task.Delay(1000).ConfigureAwait(true);
            WorkoutSession? session = await services.Sessions.FindAsync(sessionId, CancellationToken.None).ConfigureAwait(true);
            int sets = session?.Activities.Sum(static activity => activity.Sets.Count) ?? 0;
            if (sets > 0)
            {
                _ = Log.Debug(AndroidTimerCues.TAG, string.Create(System.Globalization.CultureInfo.InvariantCulture, $"run saved sets={sets} thread={(global::Android.OS.Looper.MyLooper() == global::Android.OS.Looper.MainLooper ? "main" : "other")}"));
                return;
            }
        }

        _ = Log.Warn(AndroidTimerCues.TAG, "run not saved in 90 s");
    }
}

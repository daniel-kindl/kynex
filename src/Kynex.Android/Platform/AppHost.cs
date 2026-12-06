using System;
using System.IO;
using System.Threading;
using Android.Content;
using Kynex.App;
using Kynex.Core.HeartRate;
using Kynex.Core.Recording;
using Kynex.Core.Schedule;
using Kynex.Core.Training;
using Kynex.Infrastructure.HeartRate;
using Kynex.Infrastructure.Recording;
using Kynex.Infrastructure.Schedule;
using Kynex.Infrastructure.Storage;

namespace Kynex.Android.Platform;

/// <summary>
/// The composition root: one store in the app files folder, one monotonic clock and one heart rate capture per process.
/// The clock counts the time that the device sleeps, so a rest or a workout time stays right on a locked phone. A timer
/// checks the capture once a second, so a stale value and a reconnect do not wait for the UI. A receiver clears the
/// cached time zone after a zone change, so the clock gives the new zone at the next read. The reminders use the wall
/// clock of the device, because a reminder follows the clock that the user sees. The reminder check has its own
/// lazy entry, so the alarm receiver of a restarted phone does not start the Bluetooth capture. The Health Connect sync
/// watches the workout commands and runs in the background, so a local command never waits for it.
/// </summary>
internal static class AppHost
{
    private static readonly TimeSpan s_tick = TimeSpan.FromSeconds(1);
    private static readonly Lazy<AppServices> s_services = new(Create);
    private static readonly Lazy<SqliteWorkoutStore> s_store = new(OpenStore);
    private static readonly Lazy<ScheduleCommands> s_schedule = new(static () => new ScheduleCommands(s_store.Value, TimeProvider.System));
    private static readonly Lazy<ReminderCoordinator> s_reminders = new(CreateReminders);

    /// <summary>Gets the services of the process.</summary>
    public static AppServices Services => s_services.Value;

    /// <summary>Gets the clock of the process.</summary>
    public static MonotonicClock Clock { get; } = new(new BootTimeProvider());

    /// <summary>Gets the heart rate capture of the process. The process owns it until the process ends.</summary>
    public static HeartRateCapture? HeartRate { get; private set; }

    /// <summary>Gets the timer that checks the heart rate capture once a second. The reference keeps the timer alive.</summary>
    public static Timer? HeartRateTimer { get; private set; }

    /// <summary>Gets the recording of the open session. The UI and the recording service share it.</summary>
    public static WorkoutRecording? Recording { get; private set; }

    /// <summary>Gets the one notification permission request of the process, for the workout notification and for the reminders. The activity attaches itself.</summary>
    public static ActivityNotificationAccess NotificationAccess { get; } = new();

    /// <summary>Gets the reminder check. The UI and the reminder receiver share it, so the checks run one at a time.</summary>
    public static ReminderCoordinator Reminders => s_reminders.Value;

    /// <summary>Gets the log of the reminder check.</summary>
    public static ReminderLog ReminderLog { get; } = new(new AndroidLogger<ReminderLog>());

    /// <summary>Gets the log of the recording service.</summary>
    public static RecordingLog RecordingLog { get; } = new(new AndroidLogger<RecordingLog>());

    /// <summary>Gets the monotonic time since boot, with the sleep time, for the recording log.</summary>
    public static TimeSpan Elapsed => TimeSpan.FromMilliseconds(global::Android.OS.SystemClock.ElapsedRealtime());

    /// <summary>Gets the Bluetooth permission request of the process. The activity attaches itself.</summary>
    public static ActivityBluetoothAccess BluetoothAccess { get; } = new();

    /// <summary>Gets the receiver that clears the cached time zone after a zone change. The reference keeps it alive.</summary>
    public static TimeZoneChangeReceiver? TimeZoneReceiver { get; private set; }

    /// <summary>Attaches the activity that shows to the permission requests of the app.</summary>
    /// <param name="activity">The activity.</param>
    public static void Attach(global::Android.App.Activity activity)
    {
        BluetoothAccess.Attach(activity);
        NotificationAccess.Attach(activity);
        HealthConnectHost.Access.Attach(activity);
    }

    /// <summary>Reports the result of a permission request of the app to the request that waits for it.</summary>
    /// <param name="requestCode">The request code of the permission result.</param>
    /// <returns>True when the request code belongs to a permission request of the app.</returns>
    public static bool Answered(int requestCode)
    {
        if (requestCode == ActivityBluetoothAccess.REQUEST_CODE)
        {
            BluetoothAccess.Answered();
            return true;
        }

        if (requestCode == ActivityNotificationAccess.REQUEST_CODE)
        {
            NotificationAccess.Answered();
            return true;
        }

        return HealthConnectHost.Answered(requestCode);
    }

    private static SqliteWorkoutStore OpenStore()
    {
        string folder = global::Android.App.Application.Context.FilesDir?.AbsolutePath ?? throw new InvalidOperationException("The app files folder is not available.");
        SqliteWorkoutStore store = SqliteWorkoutStore.Open(Path.Combine(folder, "kynex.db"), new AndroidLogger<SqliteWorkoutStore>());
        BackupHost.CheckAtLaunch(store);
        return store;
    }

    private static ReminderCoordinator CreateReminders()
    {
        Context context = global::Android.App.Application.Context;
        return new ReminderCoordinator(
            s_store.Value,
            s_schedule.Value,
            TimeProvider.System,
            new AlarmReminderScheduler(context),
            new ReminderNotifier(context),
            ReminderLog);
    }

    private static AppServices Create()
    {
        RecordingLog.OnProcessStarted(Elapsed);
        TimeZoneReceiver = new TimeZoneChangeReceiver();
        using (IntentFilter zoneChanged = new(Intent.ActionTimezoneChanged))
        {
            _ = global::Android.App.Application.Context.RegisterReceiver(TimeZoneReceiver, zoneChanged, ReceiverFlags.NotExported);
        }

        SqliteWorkoutStore store = s_store.Value;
        HeartRateCapture heartRate = new(
            new BleHeartRateSource(global::Android.App.Application.Context, new AndroidLogger<BleHeartRateSource>()),
            new HeartRateStore(store),
            Clock,
            new HeartRateCaptureLog(new AndroidLogger<HeartRateCaptureLog>()));
        HeartRate = heartRate;

        // The check sends each fault to the capture log, so the task of the timer never faults.
        HeartRateTimer = new Timer(_ => _ = heartRate.TickAsync(CancellationToken.None), state: null, s_tick, s_tick);
        WorkoutSessionCommands sessions = new(store, Clock);
        Recording = new WorkoutRecording(sessions, heartRate, new RecordingNotification(global::Android.App.Application.Context, NotificationAccess));
        HealthConnectServices healthConnect = HealthConnectHost.Create(store, sessions);
        return new AppServices(
            sessions,
            new RoutineCommands(store),
            new ExerciseCatalogCommands(store),
            new TrainingSettingsCommands(store),
            heartRate,
            Recording,
            s_schedule.Value,
            Reminders,
            NotificationAccess,
            BluetoothAccess,
            Clock)
        {
            HealthConnect = healthConnect,
            Backup = BackupHost.Create(store),
        };
    }

}

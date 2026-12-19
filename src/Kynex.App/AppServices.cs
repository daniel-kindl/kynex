using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Recording;
using Kynex.Core.Training;
using Kynex.Core.Updates;

namespace Kynex.App;

/// <summary>
/// The commands that the screens use. The Android host creates one instance per process with the store and the
/// process clock. The recording service uses the same commands.
/// </summary>
/// <param name="sessions">The workout session commands.</param>
/// <param name="routines">The routine commands.</param>
/// <param name="catalog">The exercise catalog commands.</param>
/// <param name="settings">The training settings commands.</param>
/// <param name="timedSets">The timed set commands.</param>
/// <param name="heartRate">The heart rate capture of the process.</param>
/// <param name="recording">The recording of the open session, shared with the recording service.</param>
/// <param name="permission">Asks for the Bluetooth permissions.</param>
/// <param name="clock">The process clock: a <see cref="MonotonicClock"/> in the app.</param>
public sealed class AppServices(
    WorkoutSessionCommands sessions,
    RoutineCommands routines,
    ExerciseCatalogCommands catalog,
    TrainingSettingsCommands settings,
    TimedSetCommands timedSets,
    HeartRateCapture heartRate,
    WorkoutRecording recording,
    IBluetoothAccess permission,
    TimeProvider clock)
{
    /// <summary>Gets the workout session commands.</summary>
    public WorkoutSessionCommands Sessions { get; } = sessions ?? throw new ArgumentNullException(nameof(sessions));

    /// <summary>Gets the routine commands.</summary>
    public RoutineCommands Routines { get; } = routines ?? throw new ArgumentNullException(nameof(routines));

    /// <summary>Gets the exercise catalog commands.</summary>
    public ExerciseCatalogCommands Catalog { get; } = catalog ?? throw new ArgumentNullException(nameof(catalog));

    /// <summary>Gets the training settings commands.</summary>
    public TrainingSettingsCommands Settings { get; } = settings ?? throw new ArgumentNullException(nameof(settings));

    /// <summary>Gets the timed set commands.</summary>
    public TimedSetCommands TimedSets { get; } = timedSets ?? throw new ArgumentNullException(nameof(timedSets));

    /// <summary>Gets the signals of the timers: the lead-in and the end of a timed set, and the end of a rest. The default does nothing. The Android host sets it.</summary>
    public ITimerCues TimerCues { get; init; } = NoTimerCues.Instance;

    /// <summary>Gets the setting Timer alerts as the cues read it. Settings sets it, and <see cref="LoadTimerAlertAsync"/> loads it at the start.</summary>
    public TimerAlertPreference TimerAlerts { get; init; } = new();

    /// <summary>Gets the timer of the running timed set. It lives as long as the process and works without a screen.</summary>
    internal TimedSetRunner TimedRunner => field ??= new TimedSetRunner(Sessions, TimedSets, Clock, TimerCues, TimerAlerts);

    /// <summary>Gets the heartbeat of the timers, for the shell and for a host that keeps the timers going with the screen off.</summary>
    public TimerPulse Pulse => field ??= new TimerPulse(TimedRunner, Recording, Clock, TimerCues, TimerAlerts);

    /// <summary>Gets the heart rate capture.</summary>
    public HeartRateCapture HeartRate { get; } = heartRate ?? throw new ArgumentNullException(nameof(heartRate));

    /// <summary>Gets the recording of the open session.</summary>
    public WorkoutRecording Recording { get; } = recording ?? throw new ArgumentNullException(nameof(recording));

    /// <summary>Gets the permission request for Bluetooth.</summary>
    public IBluetoothAccess Permission { get; } = permission ?? throw new ArgumentNullException(nameof(permission));

    /// <summary>Gets the backup commands and the file picker, or null when the host has no backup. The Android host sets it.</summary>
    public BackupServices? Backup { get; init; }

    /// <summary>Gets the updater, or null when the host has none. The Android host sets it.</summary>
    public Updater? Updates { get; init; }

    /// <summary>Gets the version of the app, as the user sees it. The Android host sets it from the installed package.</summary>
    public string Version { get; init; } = string.Empty;

    /// <summary>Gets the process clock.</summary>
    public TimeProvider Clock { get; } = clock ?? throw new ArgumentNullException(nameof(clock));

    /// <summary>Loads the stored setting Timer alerts into <see cref="TimerAlerts"/>. A read that fails leaves the setting as it is.</summary>
    /// <returns>A task that completes when the store answered.</returns>
    internal async Task LoadTimerAlertAsync()
    {
        try
        {
            TimerAlerts.Mode = await Settings.GetTimerAlertAsync(CancellationToken.None).ConfigureAwait(true);
        }
        catch (WorkoutStoreException)
        {
            // The cues keep the setting that they have. The next start or a restore reads it again.
        }
    }
}

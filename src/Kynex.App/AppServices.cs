using System;
using Kynex.Core.HeartRate;
using Kynex.Core.Recording;
using Kynex.Core.Schedule;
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
/// <param name="heartRate">The heart rate capture of the process.</param>
/// <param name="recording">The recording of the open session, shared with the recording service.</param>
/// <param name="schedule">The weekly schedule commands.</param>
/// <param name="reminders">The reminder check, shared with the alarm receiver of the host.</param>
/// <param name="reminderAccess">Asks for the notification permission when the user turns reminders on.</param>
/// <param name="permission">Asks for the Bluetooth permissions.</param>
/// <param name="clock">The process clock: a <see cref="MonotonicClock"/> in the app.</param>
public sealed class AppServices(
    WorkoutSessionCommands sessions,
    RoutineCommands routines,
    ExerciseCatalogCommands catalog,
    TrainingSettingsCommands settings,
    HeartRateCapture heartRate,
    WorkoutRecording recording,
    ScheduleCommands schedule,
    ReminderCoordinator reminders,
    IReminderAccess reminderAccess,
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

    /// <summary>Gets the heart rate capture.</summary>
    public HeartRateCapture HeartRate { get; } = heartRate ?? throw new ArgumentNullException(nameof(heartRate));

    /// <summary>Gets the recording of the open session.</summary>
    public WorkoutRecording Recording { get; } = recording ?? throw new ArgumentNullException(nameof(recording));

    /// <summary>Gets the weekly schedule commands.</summary>
    public ScheduleCommands Schedule { get; } = schedule ?? throw new ArgumentNullException(nameof(schedule));

    /// <summary>Gets the reminder check.</summary>
    public ReminderCoordinator Reminders { get; } = reminders ?? throw new ArgumentNullException(nameof(reminders));

    /// <summary>Gets the notification permission request for reminders.</summary>
    public IReminderAccess ReminderAccess { get; } = reminderAccess ?? throw new ArgumentNullException(nameof(reminderAccess));

    /// <summary>Gets the permission request for Bluetooth.</summary>
    public IBluetoothAccess Permission { get; } = permission ?? throw new ArgumentNullException(nameof(permission));

    /// <summary>
    /// Gets the Health Connect sync and its permission request, or null when the host has no sync, as in a test. The
    /// Android host always sets it, also on a phone where Health Connect is not available.
    /// </summary>
    public HealthConnectServices? HealthConnect { get; init; }

    /// <summary>Gets the backup commands and the file picker, or null when the host has no backup. The Android host sets it.</summary>
    public BackupServices? Backup { get; init; }

    /// <summary>Gets the process clock.</summary>
    public TimeProvider Clock { get; } = clock ?? throw new ArgumentNullException(nameof(clock));

    /// <summary>
    /// Gets the updater for the banner and the update screen, or null when the host has none. Then Home shows no update
    /// entry.
    /// </summary>
    public IUpdateCenter? Updates { get; init; }
}

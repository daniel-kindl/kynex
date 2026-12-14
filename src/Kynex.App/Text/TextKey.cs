using Kynex.Core.Progress;

namespace Kynex.App.Text;

/// <summary>The keys of the string resources that code reads. Views refer to their keys directly.</summary>
internal static class TextKey
{
    /// <summary>A weight in kilograms. {0} is the number.</summary>
    internal const string WEIGHT_KILOGRAMS = "WeightKilograms";

    /// <summary>A weight in pounds. {0} is the number.</summary>
    internal const string WEIGHT_POUNDS = "WeightPounds";

    /// <summary>A distance in kilometres. {0} is the number.</summary>
    internal const string DISTANCE_KILOMETRES = "DistanceKilometres";

    /// <summary>A distance in miles. {0} is the number.</summary>
    internal const string DISTANCE_MILES = "DistanceMiles";

    /// <summary>The text for a value that was not recorded. Kynex never shows 0 in its place.</summary>
    internal const string VALUE_ABSENT = "ValueAbsent";

    /// <summary>The number of exercises and sets of a session. {0} is exercises, {1} is sets.</summary>
    internal const string SESSION_SIZE = "SessionSize";

    /// <summary>The number of exercises of a routine. {0} is the number.</summary>
    internal const string ROUTINE_SIZE = "RoutineSize";

    /// <summary>The open workout on Home. {0} is the start time, {1} is the size.</summary>
    internal const string OPEN_WORKOUT = "OpenWorkout";

    /// <summary>The accessible name of a History row. {0} date, {1} time, {2} duration, {3} size, {4} the names.</summary>
    internal const string HISTORY_ROW = "HistoryRow";

    /// <summary>The secondary line of a History row. {0} is the times, {1} is the number of sets.</summary>
    internal const string HISTORY_ROW_DETAIL = "HistoryRowDetail";

    /// <summary>The name line of a History row for a workout with no activities.</summary>
    internal const string HISTORY_NO_EXERCISES = "HistoryNoExercises";

    /// <summary>The text between two names in a list of names.</summary>
    internal const string NAME_SEPARATOR = "NameSeparator";

    /// <summary>The source of a session of another app in History. {0} is the name of the app.</summary>
    internal const string HISTORY_IMPORTED_FROM = "HistoryImportedFrom";

    /// <summary>The source of a session of another app whose name the phone does not know.</summary>
    internal const string HISTORY_IMPORTED_FROM_UNKNOWN = "HistoryImportedFromUnknown";

    /// <summary>The accessible text of a session of another app. {0} date, {1} times, {2} type, {3} duration, {4} source.</summary>
    internal const string HISTORY_IMPORTED_ROW = "HistoryImportedRow";

    /// <summary>The Health Connect line before the first check.</summary>
    internal const string HEALTH_CHECKING = "HealthChecking";

    /// <summary>The Health Connect line when the phone has no Health Connect.</summary>
    internal const string HEALTH_UNAVAILABLE = "HealthUnavailable";

    /// <summary>The Health Connect line when the user never connected it.</summary>
    internal const string HEALTH_OFF = "HealthOff";

    /// <summary>The Health Connect line when a write permission is missing.</summary>
    internal const string HEALTH_PERMISSION_NEEDED = "HealthPermissionNeeded";

    /// <summary>The Health Connect line while changes wait with no failure.</summary>
    internal const string HEALTH_WAITING = "HealthWaiting";

    /// <summary>The Health Connect line after a failed attempt. {0} is the time of the next attempt.</summary>
    internal const string HEALTH_RETRYING = "HealthRetrying";

    /// <summary>The Health Connect line when Health Connect refused changes. {0} is the number of changes.</summary>
    internal const string HEALTH_FAILED = "HealthFailed";

    /// <summary>The Health Connect line when Health Connect has each workout.</summary>
    internal const string HEALTH_UP_TO_DATE = "HealthUpToDate";

    /// <summary>The number of workout changes that wait for Health Connect. {0} is the number.</summary>
    internal const string HEALTH_PENDING = "HealthPending";

    /// <summary>The detail when the read permission is missing and imported sessions stay.</summary>
    internal const string HEALTH_IMPORT_STALE = "HealthImportStale";

    /// <summary>The detail after a failed read of the sessions of other apps. {0} is the time of the next read.</summary>
    internal const string HEALTH_IMPORT_RETRYING = "HealthImportRetrying";

    /// <summary>The detail after an expired change token: older sessions of other apps can be missing or out of date.</summary>
    internal const string HEALTH_HISTORY_LIMITED = "HealthHistoryLimited";

    /// <summary>The detail when Android shows no permission request and no Health Connect screen opens: where to allow the access.</summary>
    internal const string HEALTH_ACCESS_HINT = "HealthAccessHint";

    /// <summary>The action that asks for the Health Connect permissions for the first time.</summary>
    internal const string HEALTH_CONNECT_ACTION = "HealthConnectAction";

    /// <summary>The action that asks again for a missing Health Connect permission.</summary>
    internal const string HEALTH_ALLOW_ACTION = "HealthAllowAction";

    /// <summary>The action that tries the Health Connect sync again now.</summary>
    internal const string HEALTH_RETRY_ACTION = "HealthRetryAction";

    /// <summary>The name of the strength training type of Health Connect.</summary>
    internal const string HEALTH_TYPE_STRENGTH = "HealthTypeStrength";

    /// <summary>The name of the stationary biking type of Health Connect.</summary>
    internal const string HEALTH_TYPE_STATIONARY_BIKING = "HealthTypeStationaryBiking";

    /// <summary>The name of the treadmill running type of Health Connect.</summary>
    internal const string HEALTH_TYPE_TREADMILL = "HealthTypeTreadmill";

    /// <summary>The name of the walking type of Health Connect.</summary>
    internal const string HEALTH_TYPE_WALKING = "HealthTypeWalking";

    /// <summary>The name of a Health Connect type that Kynex does not show by name.</summary>
    internal const string HEALTH_TYPE_OTHER = "HealthTypeOther";

    /// <summary>The name of the biking type of Health Connect.</summary>
    internal const string HEALTH_TYPE_BIKING = "HealthTypeBiking";

    /// <summary>The name of the running type of Health Connect.</summary>
    internal const string HEALTH_TYPE_RUNNING = "HealthTypeRunning";

    /// <summary>The status when the store could not read.</summary>
    internal const string STATUS_READ_FAILED = "StatusReadFailed";

    /// <summary>The status when the store could not save a change. The typed values stay.</summary>
    internal const string STATUS_SAVE_FAILED = "StatusSaveFailed";

    /// <summary>A set with a weight and repetitions. {0} is the weight with its unit, {1} is the repetitions.</summary>
    internal const string SET_WEIGHT_REPS = "SetWeightReps";

    /// <summary>A set with an assistance weight. {0} is the weight with its unit, {1} is the repetitions.</summary>
    internal const string SET_ASSISTED = "SetAssisted";

    /// <summary>A bodyweight set. {0} is the repetitions.</summary>
    internal const string SET_BODYWEIGHT = "SetBodyweight";

    /// <summary>A bodyweight set with an added load. {0} is the load with its unit, {1} is the repetitions.</summary>
    internal const string SET_BODYWEIGHT_LOAD = "SetBodyweightLoad";

    /// <summary>A set with repetitions only. {0} is the repetitions.</summary>
    internal const string SET_REPS = "SetReps";

    /// <summary>A set with one repetition. {0} is the repetitions.</summary>
    internal const string SET_REPS_ONE = "SetRepsOne";

    /// <summary>A set with a duration only. {0} is the duration.</summary>
    internal const string SET_DURATION = "SetDuration";

    /// <summary>A set with a weight and a duration. {0} is the weight with its unit, {1} is the duration.</summary>
    internal const string SET_WEIGHT_DURATION = "SetWeightDuration";

    /// <summary>The number of a set. {0} is the number.</summary>
    internal const string SET_NUMBER = "SetNumber";

    /// <summary>The state text of an active workout.</summary>
    internal const string STATE_ACTIVE = "StateActive";

    /// <summary>The state text of a paused workout.</summary>
    internal const string STATE_PAUSED = "StatePaused";

    /// <summary>The primary action that records a set.</summary>
    internal const string COMPLETE_SET = "CompleteSet";

    /// <summary>The primary action that saves a corrected set.</summary>
    internal const string SAVE_CORRECTION = "SaveCorrection";

    /// <summary>The title of the inputs while they correct a set. {0} is the set number text.</summary>
    internal const string CORRECTING_SET = "CorrectingSet";

    /// <summary>The status when a typed value is not valid.</summary>
    internal const string STATUS_INVALID_SET = "StatusInvalidSet";

    /// <summary>The status when a command needs an active workout.</summary>
    internal const string STATUS_PAUSED = "StatusPaused";

    /// <summary>The status when the store refused a command.</summary>
    internal const string STATUS_NOT_APPLIED = "StatusNotApplied";

    /// <summary>The question before Finish.</summary>
    internal const string FINISH_TITLE = "FinishTitle";

    /// <summary>What Finish does.</summary>
    internal const string FINISH_MESSAGE = "FinishMessage";

    /// <summary>The confirm button of Finish.</summary>
    internal const string CONFIRM_FINISH = "ConfirmFinish";

    /// <summary>The question before Discard.</summary>
    internal const string DISCARD_TITLE = "DiscardTitle";

    /// <summary>What Discard does.</summary>
    internal const string DISCARD_MESSAGE = "DiscardMessage";

    /// <summary>The confirm button of Discard.</summary>
    internal const string CONFIRM_DISCARD = "ConfirmDiscard";

    /// <summary>The question before a set is removed. {0} is the set number text.</summary>
    internal const string REMOVE_SET_TITLE = "RemoveSetTitle";

    /// <summary>What removing a set does.</summary>
    internal const string REMOVE_SET_MESSAGE = "RemoveSetMessage";

    /// <summary>The confirm button of removing a set.</summary>
    internal const string CONFIRM_REMOVE_SET = "ConfirmRemoveSet";

    /// <summary>The question before an activity is removed. {0} is its name.</summary>
    internal const string REMOVE_ACTIVITY_TITLE = "RemoveActivityTitle";

    /// <summary>What removing an activity does.</summary>
    internal const string REMOVE_ACTIVITY_MESSAGE = "RemoveActivityMessage";

    /// <summary>The confirm button of removing an activity.</summary>
    internal const string CONFIRM_REMOVE_ACTIVITY = "ConfirmRemoveActivity";

    /// <summary>The cancel button of a question.</summary>
    internal const string CANCEL = "Cancel";

    /// <summary>The symbol of kilograms.</summary>
    internal const string UNIT_KILOGRAMS = "UnitSymbolKilograms";

    /// <summary>The symbol of pounds.</summary>
    internal const string UNIT_POUNDS = "UnitSymbolPounds";

    /// <summary>The label of the weight input. {0} is the unit symbol.</summary>
    internal const string LABEL_WEIGHT = "LabelWeight";

    /// <summary>The label of the assistance input. {0} is the unit symbol.</summary>
    internal const string LABEL_ASSISTANCE = "LabelAssistance";

    /// <summary>The label of the added load input. {0} is the unit symbol.</summary>
    internal const string LABEL_ADDED_LOAD = "LabelAddedLoad";

    /// <summary>The accessible name of a picker choice. {0} is the name.</summary>
    internal const string ADD_ACTIVITY_NAME = "AddActivityName";

    /// <summary>The number of sets of an activity. {0} is the number.</summary>
    internal const string ACTIVITY_SETS = "ActivitySets";

    /// <summary>The accessible name of the select action. {0} is the name.</summary>
    internal const string SELECT_ACTIVITY_NAME = "SelectActivityName";

    /// <summary>The accessible name of the move up action. {0} is the name.</summary>
    internal const string MOVE_UP_NAME = "MoveUpName";

    /// <summary>The accessible name of the move down action. {0} is the name.</summary>
    internal const string MOVE_DOWN_NAME = "MoveDownName";

    /// <summary>The accessible name of the remove action. {0} is the name.</summary>
    internal const string REMOVE_ACTIVITY_NAME = "RemoveActivityName";

    /// <summary>The accessible name of the correct action of a set. {0} is the set number text.</summary>
    internal const string CORRECT_SET_NAME = "CorrectSetName";

    /// <summary>The accessible name of the remove action of a set. {0} is the set number text.</summary>
    internal const string REMOVE_SET_NAME = "RemoveSetName";

    /// <summary>What a set of the weight and reps form records.</summary>
    internal const string FORM_WEIGHT_REPS = "FormWeightReps";

    /// <summary>What a set of the reps form records.</summary>
    internal const string FORM_REPS = "FormReps";

    /// <summary>What a set of the assisted form records.</summary>
    internal const string FORM_ASSISTED = "FormAssisted";

    /// <summary>What a set of the duration form records.</summary>
    internal const string FORM_DURATION = "FormDuration";

    /// <summary>What a set of the weight and duration form records.</summary>
    internal const string FORM_WEIGHT_DURATION = "FormWeightDuration";

    /// <summary>What a set of the bodyweight form records.</summary>
    internal const string FORM_BODYWEIGHT = "FormBodyweight";

    /// <summary>The name of indoor cycling.</summary>
    internal const string CARDIO_INDOOR_CYCLING = "CardioIndoorCycling";

    /// <summary>The name of running.</summary>
    internal const string CARDIO_RUNNING = "CardioRunning";

    /// <summary>The name of walking.</summary>
    internal const string CARDIO_WALKING = "CardioWalking";

    /// <summary>The name of generic cardio.</summary>
    internal const string CARDIO_GENERIC = "CardioGeneric";

    /// <summary>The label of the distance input. {0} is the unit symbol.</summary>
    internal const string LABEL_DISTANCE = "LabelDistance";

    /// <summary>The symbol of kilometres.</summary>
    internal const string UNIT_KILOMETRES = "UnitSymbolKilometres";

    /// <summary>The symbol of miles.</summary>
    internal const string UNIT_MILES = "UnitSymbolMiles";

    /// <summary>The heart rate when Kynex has no heart rate data.</summary>
    internal const string HEART_RATE_UNAVAILABLE = "HeartRateUnavailable";

    /// <summary>Why the heart rate is unavailable: no sensor is connected.</summary>
    internal const string NO_SENSOR = "NoSensor";

    /// <summary>The state of a cardio block that did not start.</summary>
    internal const string CARDIO_NOT_STARTED = "CardioNotStarted";

    /// <summary>The state of a running cardio block.</summary>
    internal const string CARDIO_RUNNING_STATE = "CardioRunningState";

    /// <summary>The state of a stopped cardio block.</summary>
    internal const string CARDIO_STOPPED = "CardioStopped";

    /// <summary>The status when a typed cardio value is not valid.</summary>
    internal const string STATUS_INVALID_CARDIO = "StatusInvalidCardio";

    /// <summary>What a cardio block records.</summary>
    internal const string FORM_CARDIO = "FormCardio";

    /// <summary>The title of the summary after Finish.</summary>
    internal const string SUMMARY_TITLE = "SummaryTitle";

    /// <summary>The action that adds a forgotten set to a finished workout.</summary>
    internal const string ADD_SET = "AddSet";

    /// <summary>The status when a typed date or time is not valid, or the store refused the times.</summary>
    internal const string STATUS_INVALID_TIME = "StatusInvalidTime";

    /// <summary>The status when the notes are too long.</summary>
    internal const string STATUS_NOTES_TOO_LONG = "StatusNotesTooLong";

    /// <summary>The status when a typed cardio value of a correction is not valid.</summary>
    internal const string STATUS_INVALID_CARDIO_CORRECTION = "StatusInvalidCardioCorrection";

    /// <summary>The question before the deletion of a finished workout. {0} is the date and {1} is the start time of the workout.</summary>
    internal const string DELETE_WORKOUT_TITLE = "DeleteWorkoutTitle";

    /// <summary>What the deletion of a finished workout does.</summary>
    internal const string DELETE_WORKOUT_MESSAGE = "DeleteWorkoutMessage";

    /// <summary>The danger action that deletes a finished workout.</summary>
    internal const string CONFIRM_DELETE_WORKOUT = "ConfirmDeleteWorkout";

    /// <summary>The label of the date of a workout.</summary>
    internal const string DETAIL_DATE = "DetailDate";

    /// <summary>The label of the start time of a workout.</summary>
    internal const string DETAIL_START = "DetailStart";

    /// <summary>The label of the end time of a workout.</summary>
    internal const string DETAIL_END = "DetailEnd";

    /// <summary>The label of the paused time of a workout.</summary>
    internal const string DETAIL_PAUSED = "DetailPaused";

    /// <summary>The label of the number of exercises of a workout.</summary>
    internal const string DETAIL_EXERCISES = "DetailExercises";

    /// <summary>The label of the number of sets of a workout.</summary>
    internal const string DETAIL_SETS = "DetailSets";

    /// <summary>The start and the end time of a workout. {0} is the start, {1} is the end.</summary>
    internal const string TIME_RANGE = "TimeRange";

    /// <summary>An end time on the day after the start. {0} is the time, or the start and the end time.</summary>
    internal const string TIME_NEXT_DAY = "TimeNextDay";

    /// <summary>The label of the time of a cardio block.</summary>
    internal const string DETAIL_TIME = "DetailTime";

    /// <summary>The label of the distance of a cardio block.</summary>
    internal const string DETAIL_DISTANCE = "DetailDistance";

    /// <summary>The label of the resistance of a cardio block.</summary>
    internal const string DETAIL_RESISTANCE = "DetailResistance";

    /// <summary>The label of the measured average heart rate of a workout (HR-001).</summary>
    internal const string DETAIL_HEART_RATE = "DetailHeartRate";

    /// <summary>The label of the average heart rate that the user typed for a cardio block.</summary>
    internal const string DETAIL_TYPED_AVERAGE_HEART_RATE = "DetailTypedAverageHeartRate";

    /// <summary>The label of the peak heart rate that the user typed for a cardio block.</summary>
    internal const string DETAIL_TYPED_PEAK_HEART_RATE = "DetailTypedPeakHeartRate";

    /// <summary>The label of the peak heart rate of a cardio block.</summary>
    internal const string DETAIL_PEAK_HEART_RATE = "DetailPeakHeartRate";

    /// <summary>A heart rate. {0} is the number of beats per minute.</summary>
    internal const string HEART_RATE_BPM = "HeartRateBpm";

    /// <summary>Why the heart rate is unavailable: no workout records. Kynex records heart rate during a workout.</summary>
    internal const string HEART_RATE_IDLE = "HeartRateIdle";

    /// <summary>The source of a live heart rate. {0} is the sensor name.</summary>
    internal const string HEART_RATE_FROM = "HeartRateFrom";

    /// <summary>Kynex connects to the sensor. {0} is the sensor name.</summary>
    internal const string HEART_RATE_CONNECTING = "HeartRateConnecting";

    /// <summary>The sensor is connected and sent no value yet. {0} is the sensor name.</summary>
    internal const string HEART_RATE_WAITING = "HeartRateWaiting";

    /// <summary>The last value had no skin contact or was not a heart rate. {0} is the sensor name.</summary>
    internal const string HEART_RATE_NO_CONTACT = "HeartRateNoContact";

    /// <summary>The sensor sent no value for 5 seconds. {0} is the sensor name.</summary>
    internal const string HEART_RATE_STALE = "HeartRateStale";

    /// <summary>The sensor disconnected and Kynex connects again. {0} is the sensor name.</summary>
    internal const string HEART_RATE_RECONNECTING = "HeartRateReconnecting";

    /// <summary>Why the heart rate is unavailable: the Bluetooth permission is off.</summary>
    internal const string HEART_RATE_PERMISSION = "HeartRatePermission";

    /// <summary>Why the heart rate is unavailable: Bluetooth is off.</summary>
    internal const string HEART_RATE_BLUETOOTH_OFF = "HeartRateBluetoothOff";

    /// <summary>The name of a sensor that advertises no name.</summary>
    internal const string SENSOR_UNNAMED = "SensorUnnamed";

    /// <summary>The preferred sensor when the user has not selected one.</summary>
    internal const string SENSOR_NONE = "SensorNone";

    /// <summary>The accessible name of the button that selects a sensor. {0} is the sensor name.</summary>
    internal const string SENSOR_USE = "SensorUse";

    /// <summary>The status when the store did not save or forget the sensor.</summary>
    internal const string STATUS_SENSOR_SAVE_FAILED = "StatusSensorSaveFailed";

    /// <summary>The unfinished workout on Home after the process ended. {0} is the time of the last stored entry.</summary>
    internal const string RECOVERY_STOPPED_AT = "RecoveryStoppedAt";

    /// <summary>The unfinished workout on Home after the process ended, when no entry gives the time.</summary>
    internal const string RECOVERY_STOPPED = "RecoveryStopped";

    /// <summary>A gap in which Kynex did not record (AC-020). {0} is the start, {1} is the end.</summary>
    internal const string HEART_RATE_GAP = "HeartRateGap";

    /// <summary>A newer version that Kynex can offer. {0} is the version.</summary>
    internal const string UPDATE_AVAILABLE = "UpdateAvailable";

    /// <summary>The update status before the first check.</summary>
    internal const string UPDATE_NOT_CHECKED = "UpdateNotChecked";

    /// <summary>The update status while a check runs.</summary>
    internal const string UPDATE_CHECKING = "UpdateChecking";

    /// <summary>The update status when no newer version is available.</summary>
    internal const string UPDATE_CURRENT = "UpdateCurrent";

    /// <summary>The update status when the check failed.</summary>
    internal const string UPDATE_CHECK_FAILED = "UpdateCheckFailed";

    /// <summary>The update status when GitHub limits the checks for a short time.</summary>
    internal const string UPDATE_CHECK_LIMITED = "UpdateCheckLimited";

    /// <summary>The update status when the signed revocation list withdraws the installed version (R-053).</summary>
    internal const string UPDATE_INSTALLED_REVOKED = "UpdateInstalledRevoked";

    /// <summary>The update status when the installed version is withdrawn and a newer version is offered (AC-053).</summary>
    internal const string UPDATE_INSTALLED_REVOKED_OFFER = "UpdateInstalledRevokedOffer";

    /// <summary>The update status of a build that has no update key.</summary>
    internal const string UPDATE_NOT_CONFIGURED = "UpdateNotConfigured";

    /// <summary>The text when a release has no notes.</summary>
    internal const string UPDATE_NO_NOTES = "UpdateNoNotes";

    /// <summary>The download action. {0} is the size in megabytes.</summary>
    internal const string UPDATE_DOWNLOAD = "UpdateDownload";

    /// <summary>The download progress. {0} is the downloaded size, {1} is the full size, both in megabytes.</summary>
    internal const string UPDATE_PROGRESS = "UpdateProgress";

    /// <summary>The download failed because the free space is too low.</summary>
    internal const string UPDATE_FAILED_STORAGE = "UpdateFailedStorage";

    /// <summary>The download failed because of the connection or the server.</summary>
    internal const string UPDATE_FAILED_NETWORK = "UpdateFailedNetwork";

    /// <summary>The download failed because GitHub limits the requests.</summary>
    internal const string UPDATE_FAILED_RATE = "UpdateFailedRate";

    /// <summary>The download failed because GitHub did not give the file.</summary>
    internal const string UPDATE_FAILED_SOURCE = "UpdateFailedSource";

    /// <summary>The downloaded file did not match the signed size or SHA-256.</summary>
    internal const string UPDATE_FAILED_MISMATCH = "UpdateFailedMismatch";

    /// <summary>The download failed because Kynex could not write the file.</summary>
    internal const string UPDATE_FAILED_SAVE = "UpdateFailedSave";

    /// <summary>The action that installs the pending APK.</summary>
    internal const string UPDATE_INSTALL = "UpdateInstall";

    /// <summary>A workout is open, so the pending APK waits.</summary>
    internal const string UPDATE_INSTALL_BLOCKED = "UpdateInstallBlocked";

    /// <summary>Kynex runs the checks before the installation.</summary>
    internal const string UPDATE_INSTALL_CHECKING = "UpdateInstallChecking";

    /// <summary>The Android installer asks the user to confirm.</summary>
    internal const string UPDATE_INSTALL_HANDED_OFF = "UpdateInstallHandedOff";

    /// <summary>Android does not allow Kynex to install apps, and how to allow it.</summary>
    internal const string UPDATE_INSTALL_PERMISSION = "UpdateInstallPermission";

    /// <summary>The action that opens the Android setting for installs.</summary>
    internal const string UPDATE_INSTALL_SETTINGS = "UpdateInstallSettings";

    /// <summary>The user cancelled the Android installer.</summary>
    internal const string UPDATE_INSTALL_CANCELLED = "UpdateInstallCancelled";

    /// <summary>The Android installer failed.</summary>
    internal const string UPDATE_INSTALL_FAILED = "UpdateInstallFailed";

    /// <summary>The free space is too small for the installation and the first start of the new version.</summary>
    internal const string UPDATE_INSTALL_STORAGE = "UpdateInstallStorage";

    /// <summary>The APK does not agree with the signed release data. Kynex deleted it.</summary>
    internal const string UPDATE_INSTALL_REJECTED = "UpdateInstallRejected";

    /// <summary>Kynex cannot install the update now.</summary>
    internal const string UPDATE_INSTALL_UNAVAILABLE = "UpdateInstallUnavailable";

    /// <summary>The release is not offered now, for example because it is revoked.</summary>
    internal const string UPDATE_FAILED_GONE = "UpdateFailedGone";

    /// <summary>The check before the download did not confirm the release.</summary>
    internal const string UPDATE_FAILED_UNCONFIRMED = "UpdateFailedUnconfirmed";

    /// <summary>The check before the download offered a different release.</summary>
    internal const string UPDATE_FAILED_CHANGED = "UpdateFailedChanged";

    /// <summary>Android did not accept the download job.</summary>
    internal const string UPDATE_FAILED_NOT_STARTED = "UpdateFailedNotStarted";

    /// <summary>The reminder of a planned routine. {0} is the time of day.</summary>
    internal const string SCHEDULE_REMINDER_AT = "ScheduleReminderAt";

    /// <summary>A planned routine with no reminder time.</summary>
    internal const string SCHEDULE_NO_REMINDER = "ScheduleNoReminder";

    /// <summary>The next date of a planned routine. {0} is the date.</summary>
    internal const string SCHEDULE_NEXT = "ScheduleNext";

    /// <summary>A planned routine whose next date the user skipped. {0} is the date.</summary>
    internal const string SCHEDULE_SKIPPED = "ScheduleSkipped";

    /// <summary>A planned routine that the user already trained on its next date. {0} is the date.</summary>
    internal const string SCHEDULE_DONE = "ScheduleDone";

    /// <summary>The label of the button that skips the next date of a planned routine.</summary>
    internal const string SCHEDULE_SKIP = "ScheduleSkip";

    /// <summary>The label of the button that takes back the skip of the next date.</summary>
    internal const string SCHEDULE_UNSKIP = "ScheduleUnskip";

    /// <summary>The accessible name of the button that adds a routine to a weekday. {0} is the weekday.</summary>
    internal const string SCHEDULE_ADD_NAME = "ScheduleAddName";

    /// <summary>The accessible name of the button that moves a planned routine. {0} is the routine.</summary>
    internal const string SCHEDULE_MOVE_NAME = "ScheduleMoveName";

    /// <summary>The accessible name of the button that sets the reminder time. {0} is the routine.</summary>
    internal const string SCHEDULE_TIME_NAME = "ScheduleTimeName";

    /// <summary>The accessible name of the button that skips a date. {0} is the routine, {1} is the date.</summary>
    internal const string SCHEDULE_SKIP_NAME = "ScheduleSkipName";

    /// <summary>The accessible name of the button that takes back a skip. {0} is the routine, {1} is the date.</summary>
    internal const string SCHEDULE_UNSKIP_NAME = "ScheduleUnskipName";

    /// <summary>The accessible name of the button that removes a planned routine. {0} is the routine, {1} is the weekday.</summary>
    internal const string SCHEDULE_REMOVE_NAME = "ScheduleRemoveName";

    /// <summary>The title of the list of routines to add to a weekday. {0} is the weekday.</summary>
    internal const string SCHEDULE_CHOOSE_ROUTINE = "ScheduleChooseRoutine";

    /// <summary>The title of the list of weekdays to move a routine to. {0} is the routine.</summary>
    internal const string SCHEDULE_CHOOSE_DAY = "ScheduleChooseDay";

    /// <summary>The title of the reminder time entry. {0} is the routine.</summary>
    internal const string SCHEDULE_SET_TIME = "ScheduleSetTime";

    /// <summary>The error for a typed reminder time that is not a time of the day.</summary>
    internal const string SCHEDULE_TIME_INVALID = "ScheduleTimeInvalid";

    /// <summary>The status when a routine is already planned on a weekday.</summary>
    internal const string SCHEDULE_DUPLICATE = "ScheduleDuplicate";

    /// <summary>The question before a planned routine goes. {0} is the routine.</summary>
    internal const string SCHEDULE_REMOVE_TITLE = "ScheduleRemoveTitle";

    /// <summary>What removing a planned routine does and does not do.</summary>
    internal const string SCHEDULE_REMOVE_MESSAGE = "ScheduleRemoveMessage";

    /// <summary>The name of the action that removes a planned routine.</summary>
    internal const string SCHEDULE_CONFIRM_REMOVE = "ScheduleConfirmRemove";

    /// <summary>The state text when reminders are on.</summary>
    internal const string REMINDERS_ON = "RemindersOnText";

    /// <summary>The state text when reminders are off.</summary>
    internal const string REMINDERS_OFF = "RemindersOffText";

    /// <summary>The label of the button that turns reminders on.</summary>
    internal const string REMINDERS_TURN_ON = "RemindersTurnOn";

    /// <summary>The label of the button that turns reminders off.</summary>
    internal const string REMINDERS_TURN_OFF = "RemindersTurnOff";

    /// <summary>The text when reminders are on and the notifications of Kynex are blocked.</summary>
    internal const string REMINDERS_BLOCKED = "RemindersBlocked";

    /// <summary>The text when reminders are on and the platform did not set the alarm for the next reminder.</summary>
    internal const string REMINDERS_ALARM_REJECTED = "RemindersAlarmRejected";

    /// <summary>The position of a warm-up set. {0} is the number.</summary>
    internal const string SET_NUMBER_WARM_UP = "SetNumberWarmUp";

    /// <summary>The label of the lower limit of a zone. {0} is the zone number.</summary>
    internal const string ZONE_LIMIT_START = "ZoneLimitStart";

    /// <summary>The label of the upper limit of the top zone. {0} is the zone number.</summary>
    internal const string ZONE_LIMIT_TOP = "ZoneLimitTop";

    /// <summary>The zone settings when no age and no maximum heart rate are saved.</summary>
    internal const string ZONES_NOT_CONFIGURED = "ZonesNotConfigured";

    /// <summary>The zone settings with an entered maximum. {0} is the maximum in bpm.</summary>
    internal const string ZONES_ENTERED = "ZonesEntered";

    /// <summary>The zone settings with a maximum from the age. {0} is the maximum in bpm.</summary>
    internal const string ZONES_ESTIMATED = "ZonesEstimated";

    /// <summary>The name of a heart rate zone. {0} is the zone number.</summary>
    internal const string ZONE_NAME = "ZoneName";

    /// <summary>A heart rate range. {0} is the lowest bpm, {1} is the highest bpm.</summary>
    internal const string HEART_RATE_RANGE = "HeartRateRange";

    /// <summary>The status when the zone values are not valid.</summary>
    internal const string STATUS_INVALID_ZONES = "StatusInvalidZones";

    /// <summary>The status after the zone settings are saved.</summary>
    internal const string STATUS_ZONES_SAVED = "StatusZonesSaved";

    /// <summary>The label of the heart rate coverage of a workout.</summary>
    internal const string DETAIL_COVERAGE = "DetailCoverage";

    /// <summary>The coverage of a workout. {0} is the covered time, {1} is the active time, {2} is the percent.</summary>
    internal const string COVERAGE_VALUE = "CoverageValue";

    /// <summary>The label of the covered time outside each zone.</summary>
    internal const string DETAIL_OUT_OF_RANGE = "DetailOutOfRange";

    /// <summary>The heart rate summary when no valid reading covers the workout.</summary>
    internal const string HEART_RATE_NO_COVERAGE = "HeartRateNoCoverage";

    /// <summary>The zones of a workout that started with no zone settings.</summary>
    internal const string ZONES_NONE_AT_START = "ZonesNoneAtStart";

    /// <summary>The zones of a workout from its start. {0} is the maximum in bpm.</summary>
    internal const string ZONES_FROM_START = "ZonesFromStart";

    /// <summary>The zones of a workout after a recalculation. {0} is the date, {1} is the maximum in bpm.</summary>
    internal const string ZONES_RECALCULATED = "ZonesRecalculated";

    /// <summary>The zone times when no valid reading covers the workout.</summary>
    internal const string ZONES_UNAVAILABLE = "ZonesUnavailable";

    /// <summary>The status when a recalculation has no zone settings.</summary>
    internal const string STATUS_ZONES_NOT_CONFIGURED = "StatusZonesNotConfigured";

    /// <summary>The status after a recalculation.</summary>
    internal const string STATUS_ZONES_RECALCULATED = "StatusZonesRecalculated";

    /// <summary>The period choice of the last 4 weeks.</summary>
    internal const string PERIOD_FOUR_WEEKS = "PeriodFourWeeks";

    /// <summary>The period choice of the last 12 weeks.</summary>
    internal const string PERIOD_TWELVE_WEEKS = "PeriodTwelveWeeks";

    /// <summary>The period choice of all workouts.</summary>
    internal const string PERIOD_ALL = "PeriodAll";

    /// <summary>The summary of a period. {0} is the number of workouts, {1} is the volume.</summary>
    internal const string PROGRESS_SUMMARY = "ProgressSummary";

    /// <summary>A lifted volume in kilograms. {0} is the number.</summary>
    internal const string VOLUME_KILOGRAMS = "VolumeKilograms";

    /// <summary>A lifted volume in pounds. {0} is the number.</summary>
    internal const string VOLUME_POUNDS = "VolumePounds";

    /// <summary>The title of a volume chart in kilograms.</summary>
    internal const string CHART_VOLUME_KILOGRAMS = "ChartVolumeKilograms";

    /// <summary>The title of a volume chart in pounds.</summary>
    internal const string CHART_VOLUME_POUNDS = "ChartVolumePounds";

    /// <summary>The title of an assistance chart in kilograms.</summary>
    internal const string CHART_ASSISTANCE_KILOGRAMS = "ChartAssistanceKilograms";

    /// <summary>The title of an assistance chart in pounds.</summary>
    internal const string CHART_ASSISTANCE_POUNDS = "ChartAssistancePounds";

    /// <summary>The title of a repetitions chart.</summary>
    internal const string CHART_REPETITIONS = "ChartRepetitions";

    /// <summary>The title of a time chart with values below one hour, as m:ss.</summary>
    internal const string CHART_TIME = "ChartTime";

    /// <summary>The title of a time chart with a value of one hour or more, as h:mm:ss.</summary>
    internal const string CHART_TIME_HOURS = "ChartTimeHours";

    /// <summary>The title of the volume chart of a muscle group in kilograms. {0} is the muscle group.</summary>
    internal const string CHART_MUSCLE_KILOGRAMS = "ChartMuscleKilograms";

    /// <summary>The title of the volume chart of a muscle group in pounds. {0} is the muscle group.</summary>
    internal const string CHART_MUSCLE_POUNDS = "ChartMusclePounds";

    /// <summary>The label of the muscle group choices of the muscle trend.</summary>
    internal const string MUSCLE_GROUP_TITLE = "MuscleGroupTitle";

    /// <summary>The title of a distance chart in kilometres.</summary>
    internal const string CHART_DISTANCE_KILOMETRES = "ChartDistanceKilometres";

    /// <summary>The title of a distance chart in miles.</summary>
    internal const string CHART_DISTANCE_MILES = "ChartDistanceMiles";

    /// <summary>The title of an average heart rate chart.</summary>
    internal const string CHART_HEART_RATE = "ChartHeartRate";

    /// <summary>The text alternative of a chart. {0} title, {1} workouts, {2} and {3} lowest value and date, {4} and {5} highest value and date, {6} newest value.</summary>
    internal const string CHART_SUMMARY = "ChartSummary";

    /// <summary>The text alternative of a chart with no value.</summary>
    internal const string CHART_NO_VALUES = "ChartNoValues";

    /// <summary>The value of a workout that has no value.</summary>
    internal const string CHART_NO_VALUE = "ChartNoValue";

    /// <summary>The cue for missing values. {0} is the number of workouts.</summary>
    internal const string CHART_MISSING = "ChartMissing";

    /// <summary>The accessible name of a bar. {0} is the date, {1} is the value.</summary>
    internal const string CHART_BAR_NAME = "ChartBarName";

    /// <summary>The cardio series choice of time.</summary>
    internal const string SERIES_TIME = "SeriesTime";

    /// <summary>The cardio series choice of distance.</summary>
    internal const string SERIES_DISTANCE = "SeriesDistance";

    /// <summary>The cardio series choice of the average heart rate.</summary>
    internal const string SERIES_AVERAGE_HEART_RATE = "SeriesAverageHeartRate";

    /// <summary>The label of a personal record with its date. {0} is the kind of record, {1} is the date.</summary>
    internal const string RECORD_LABEL = "RecordLabel";

    /// <summary>The heaviest load for a rep count. {0} is the reps.</summary>
    internal const string RECORD_HEAVIEST_FOR_REPETITIONS = "RecordHeaviestForRepetitions";

    /// <summary>The heaviest load for one repetition. {0} is the reps.</summary>
    internal const string RECORD_HEAVIEST_FOR_REPETITIONS_ONE = "RecordHeaviestForRepetitionsOne";

    /// <summary>The least assistance for a rep count. {0} is the reps.</summary>
    internal const string RECORD_LEAST_ASSISTANCE = "RecordLeastAssistance";

    /// <summary>The least assistance for one repetition. {0} is the reps.</summary>
    internal const string RECORD_LEAST_ASSISTANCE_ONE = "RecordLeastAssistanceOne";

    /// <summary>The record of the most reps.</summary>
    internal const string RECORD_MOST_REPETITIONS = "RecordMostRepetitions";

    /// <summary>The record of the longest time.</summary>
    internal const string RECORD_LONGEST_DURATION = "RecordLongestDuration";

    /// <summary>The record of the heaviest weight.</summary>
    internal const string RECORD_HEAVIEST_LOAD = "RecordHeaviestLoad";

    /// <summary>The volume share of a muscle group. {0} is the volume, {1} is the percent.</summary>
    internal const string MUSCLE_SHARE = "MuscleShare";

    /// <summary>The volume of exercises with no muscle group.</summary>
    internal const string MUSCLE_UNASSIGNED = "MuscleUnassigned";

    /// <summary>The newest value and the value before it. {0} is the newest, {1} is the one before.</summary>
    internal const string PROGRESS_COMPARISON = "ProgressComparison";

    /// <summary>The workouts with zone times. {0} is the number with zone times, {1} is all workouts.</summary>
    internal const string PROGRESS_ZONE_COVERAGE = "ProgressZoneCoverage";

    /// <summary>Gets the key of the name of a muscle group.</summary>
    /// <param name="group">The muscle group.</param>
    /// <returns>For example "Muscle.Chest".</returns>
    internal static string Muscle(MuscleGroup group)
    {
        return "Muscle." + group.ToString();
    }

    /// <summary>Gets the key of the string resource that has the name of a built-in exercise.</summary>
    /// <param name="builtInKey">The stable key of the built-in exercise.</param>
    /// <returns>For example "ExerciseName.back-squat".</returns>
    internal static string ExerciseName(string builtInKey)
    {
        return "ExerciseName." + builtInKey;
    }

    /// <summary>The action that starts a new workout from a finished one.</summary>
    internal const string REPEAT_WORKOUT = "RepeatWorkout";

    /// <summary>The action, and the title of the name sheet, that saves a finished workout as a routine.</summary>
    internal const string SAVE_AS_ROUTINE = "SaveAsRoutine";

    /// <summary>The save button of the name sheet when it saves a finished workout as a routine.</summary>
    internal const string SAVE_ROUTINE = "SaveRoutine";

    /// <summary>The error when the typed routine name is empty.</summary>
    internal const string ROUTINE_NAME_REQUIRED = "RoutineNameRequired";

    /// <summary>The text after Kynex saved a workout as a routine. {0} is the name.</summary>
    internal const string ROUTINE_SAVED = "RoutineSaved";

    /// <summary>The status when the weekly schedule plans a routine that the user deletes.</summary>
    internal const string ROUTINE_SCHEDULED = "RoutineScheduled";

    /// <summary>The status when a routine command did not apply.</summary>
    internal const string STATUS_ROUTINE_NOT_APPLIED = "StatusRoutineNotApplied";

    /// <summary>The newest finished workout on Workouts. {0} is the date, {1} is the size.</summary>
    internal const string LAST_WORKOUT = "LastWorkout";

    /// <summary>The accessible name of the repeat of the newest finished workout. {0} is the date.</summary>
    internal const string REPEAT_LAST_NAME = "RepeatLastName";

    /// <summary>The number of targets of a routine activity. {0} is the number.</summary>
    internal const string ROUTINE_TARGETS = "RoutineTargets";

    /// <summary>The title of the name sheet when it renames a routine.</summary>
    internal const string RENAME_ROUTINE = "RenameRoutine";

    /// <summary>The save button of the name sheet when it renames a routine.</summary>
    internal const string SAVE_NAME = "SaveName";

    /// <summary>The title of the name sheet when it creates a routine.</summary>
    internal const string NEW_ROUTINE = "NewRoutine";

    /// <summary>The save button of the name sheet when it creates a routine.</summary>
    internal const string CREATE_ROUTINE = "CreateRoutine";

    /// <summary>The accessible name of the edit action of a routine row. {0} is the name.</summary>
    internal const string EDIT_ROUTINE_NAME = "EditRoutineName";

    /// <summary>The question before the delete of a routine. {0} is the name.</summary>
    internal const string DELETE_ROUTINE_TITLE = "DeleteRoutineTitle";

    /// <summary>What the delete of a routine does.</summary>
    internal const string DELETE_ROUTINE_MESSAGE = "DeleteRoutineMessage";

    /// <summary>The confirm button of the delete of a routine.</summary>
    internal const string CONFIRM_DELETE_ROUTINE = "ConfirmDeleteRoutine";

    /// <summary>The primary action that adds a target to a routine activity.</summary>
    internal const string ADD_TARGET = "AddTarget";

    /// <summary>The primary action that saves a changed target.</summary>
    internal const string SAVE_TARGET = "SaveTarget";

    /// <summary>The number of a target. {0} is the number.</summary>
    internal const string TARGET_NUMBER = "TargetNumber";

    /// <summary>The accessible name of the change action of a target. {0} is the target number text.</summary>
    internal const string CORRECT_TARGET_NAME = "CorrectTargetName";

    /// <summary>The accessible name of the remove action of a target. {0} is the target number text.</summary>
    internal const string REMOVE_TARGET_NAME = "RemoveTargetName";

    /// <summary>The question before the remove of a target. {0} is the target number text.</summary>
    internal const string REMOVE_TARGET_TITLE = "RemoveTargetTitle";

    /// <summary>What the remove of a target does.</summary>
    internal const string REMOVE_TARGET_MESSAGE = "RemoveTargetMessage";

    /// <summary>The confirm button of the remove of a target.</summary>
    internal const string CONFIRM_REMOVE_TARGET = "ConfirmRemoveTarget";

    /// <summary>The question before the remove of a routine activity. {0} is the exercise name.</summary>
    internal const string REMOVE_ROUTINE_ACTIVITY_TITLE = "RemoveRoutineActivityTitle";

    /// <summary>What the remove of a routine activity does.</summary>
    internal const string REMOVE_ROUTINE_ACTIVITY_MESSAGE = "RemoveRoutineActivityMessage";

    /// <summary>The confirm button of the remove of a routine activity.</summary>
    internal const string CONFIRM_REMOVE_ROUTINE_ACTIVITY = "ConfirmRemoveRoutineActivity";

    /// <summary>The stored rest of a routine activity. {0} is the duration.</summary>
    internal const string REST_IS = "RestIs";

    /// <summary>The text when a routine activity uses the exercise or global rest default.</summary>
    internal const string REST_USES_DEFAULT = "RestUsesDefault";

    /// <summary>The status when the typed rest is not a duration from zero to one day.</summary>
    internal const string STATUS_INVALID_REST = "StatusInvalidRest";

    /// <summary>The suggested name of a new backup file. {0} is the date as yyyy-MM-dd.</summary>
    internal const string BACKUP_FILE_NAME = "BackupFileName";

    /// <summary>The outcome of an export with a password. {0} is the number of workouts.</summary>
    internal const string BACKUP_SAVED = "BackupSaved";

    /// <summary>The outcome of an export without a password. {0} is the number of workouts.</summary>
    internal const string BACKUP_SAVED_PLAIN = "BackupSavedPlain";

    /// <summary>The input error of a password that is too short. {0} is the minimum length.</summary>
    internal const string BACKUP_PASSWORD_SHORT = "BackupPasswordShort";

    /// <summary>The input error of two passwords that are not the same.</summary>
    internal const string BACKUP_PASSWORD_DIFFERENT = "BackupPasswordDifferent";

    /// <summary>The input error of an export with no password and no choice to save without one.</summary>
    internal const string BACKUP_PASSWORD_NEEDED = "BackupPasswordNeeded";

    /// <summary>The outcome of an export that could not write the complete file.</summary>
    internal const string BACKUP_EXPORT_FAILED = "BackupExportFailed";

    /// <summary>The summary of a picked backup file. {0} date, {1} workouts, {2} routines, {3} custom exercises.</summary>
    internal const string RESTORE_SUMMARY = "RestoreSummary";

    /// <summary>The preview text when the backup changes nothing.</summary>
    internal const string RESTORE_NO_CHANGE = "RestoreNoChange";

    /// <summary>The preview label of the items that the backup adds.</summary>
    internal const string RESTORE_COUNT_ADD = "RestoreCountAdd";

    /// <summary>The preview label of the items that are the same.</summary>
    internal const string RESTORE_COUNT_IDENTICAL = "RestoreCountIdentical";

    /// <summary>The preview label of the items that are different.</summary>
    internal const string RESTORE_COUNT_CONFLICT = "RestoreCountConflict";

    /// <summary>The preview label of the items that the phone deleted.</summary>
    internal const string RESTORE_COUNT_DELETED_ON_PHONE = "RestoreCountDeletedOnPhone";

    /// <summary>The preview label of the items that the backup deleted.</summary>
    internal const string RESTORE_COUNT_DELETE_LOCAL = "RestoreCountDeleteLocal";

    /// <summary>The preview label of the items that a replace overwrites.</summary>
    internal const string RESTORE_COUNT_REPLACE_LOCAL = "RestoreCountReplaceLocal";

    /// <summary>The preview label of the items that a replace removes.</summary>
    internal const string RESTORE_COUNT_REMOVE_LOCAL = "RestoreCountRemoveLocal";

    /// <summary>The preview label of the deletions that the backup adds.</summary>
    internal const string RESTORE_COUNT_ADD_TOMBSTONE = "RestoreCountAddTombstone";

    /// <summary>The change of one record that the restore adds.</summary>
    internal const string RESTORE_NAMED_ADD = "RestoreNamedAdd";

    /// <summary>The change of one record that the backup deleted.</summary>
    internal const string RESTORE_NAMED_DELETE_LOCAL = "RestoreNamedDeleteLocal";

    /// <summary>The change of one record that the restore replaces.</summary>
    internal const string RESTORE_NAMED_REPLACE_LOCAL = "RestoreNamedReplaceLocal";

    /// <summary>The change of one record that the backup does not have.</summary>
    internal const string RESTORE_NAMED_REMOVE_LOCAL = "RestoreNamedRemoveLocal";

    /// <summary>The title of a workout with two versions. {0} is the date.</summary>
    internal const string CONFLICT_WORKOUT = "ConflictWorkout";

    /// <summary>The title of a routine with two versions. {0} is the name.</summary>
    internal const string CONFLICT_ROUTINE = "ConflictRoutine";

    /// <summary>The title of an exercise with two versions. {0} is the name.</summary>
    internal const string CONFLICT_EXERCISE = "ConflictExercise";

    /// <summary>The title of the settings with two versions.</summary>
    internal const string CONFLICT_SETTINGS = "ConflictSettings";

    /// <summary>The title of the weekly schedule with two versions.</summary>
    internal const string CONFLICT_SCHEDULE = "ConflictSchedule";

    /// <summary>The detail of an item that the backup deleted and the phone changed.</summary>
    internal const string CONFLICT_BACKUP_DELETES = "ConflictBackupDeletes";

    /// <summary>The choice that keeps the version on the phone.</summary>
    internal const string CHOICE_KEEP_LOCAL = "ChoiceKeepLocal";

    /// <summary>The choice that uses the version in the backup.</summary>
    internal const string CHOICE_USE_BACKUP = "ChoiceUseBackup";

    /// <summary>The choice that keeps both versions.</summary>
    internal const string CHOICE_KEEP_BOTH = "ChoiceKeepBoth";

    /// <summary>The accessible name of a choice. {0} is the item, {1} is the choice.</summary>
    internal const string CHOICE_NAME = "ChoiceName";

    /// <summary>The hint when an item has no chosen version.</summary>
    internal const string RESTORE_CHOICES_MISSING = "RestoreChoicesMissing";

    /// <summary>The title of the question before a replace.</summary>
    internal const string RESTORE_REPLACE_TITLE = "RestoreReplaceTitle";

    /// <summary>The message of the question before a replace.</summary>
    internal const string RESTORE_REPLACE_MESSAGE = "RestoreReplaceMessage";

    /// <summary>The confirm button of the question before a replace.</summary>
    internal const string RESTORE_CONFIRM_REPLACE = "RestoreConfirmReplace";

    /// <summary>The outcome of a restore.</summary>
    internal const string RESTORE_DONE = "RestoreDone";

    /// <summary>The failure of a file that is not a backup file.</summary>
    internal const string BACKUP_NOT_A_BACKUP = "BackupNotABackup";

    /// <summary>The failure of a wrong password.</summary>
    internal const string BACKUP_WRONG_PASSWORD = "BackupWrongPassword";

    /// <summary>The failure of a damaged file.</summary>
    internal const string BACKUP_DAMAGED = "BackupDamaged";

    /// <summary>The failure of a file that passes a limit.</summary>
    internal const string BACKUP_TOO_LARGE = "BackupTooLarge";

    /// <summary>The failure of a file from a newer version of Kynex.</summary>
    internal const string BACKUP_NEWER_VERSION = "BackupNewerVersion";

    /// <summary>The failure of a file with data that Kynex refuses.</summary>
    internal const string BACKUP_INVALID_CONTENT = "BackupInvalidContent";

    /// <summary>The failure of a restore while a workout is open.</summary>
    internal const string BACKUP_WORKOUT_OPEN = "BackupWorkoutOpen";

    /// <summary>The failure of a restore after the data changed.</summary>
    internal const string BACKUP_CHANGED = "BackupChanged";

    /// <summary>The failure when the phone has not enough free storage.</summary>
    internal const string BACKUP_STORAGE_FULL = "BackupStorageFull";

    /// <summary>The failure when the store could not complete the operation.</summary>
    internal const string BACKUP_STORE_FAILED = "BackupStoreFailed";
}

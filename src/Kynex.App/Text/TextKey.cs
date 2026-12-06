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

    /// <summary>The accessible name of a History row. {0} date, {1} time, {2} duration, {3} size.</summary>
    internal const string HISTORY_ROW = "HistoryRow";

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

    /// <summary>The label of the average heart rate of a cardio block.</summary>
    internal const string DETAIL_HEART_RATE = "DetailHeartRate";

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

    /// <summary>Gets the key of the string resource that has the name of a built-in exercise.</summary>
    /// <param name="builtInKey">The stable key of the built-in exercise.</param>
    /// <returns>For example "ExerciseName.back-squat".</returns>
    internal static string ExerciseName(string builtInKey)
    {
        return "ExerciseName." + builtInKey;
    }
}

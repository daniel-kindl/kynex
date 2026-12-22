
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

    /// <summary>The open workout on Train. {0} is the start time, {1} is the size.</summary>
    internal const string OPEN_WORKOUT = "OpenWorkout";

    /// <summary>The accessible name of a History row. {0} date, {1} time, {2} duration, {3} size, {4} the names.</summary>
    internal const string HISTORY_ROW = "HistoryRow";

    /// <summary>The choice of History that shows the workouts as a list.</summary>
    internal const string HISTORY_LIST = "HistoryList";

    /// <summary>The choice of History that shows the workouts in a calendar.</summary>
    internal const string HISTORY_CALENDAR = "HistoryCalendar";

    /// <summary>What a screen reader says for a day of the calendar: the date and the number of workouts.</summary>
    internal const string HISTORY_DAY = "HistoryDay";

    /// <summary>What a screen reader says for a day of the calendar with one workout.</summary>
    internal const string HISTORY_DAY_ONE = "HistoryDayOne";

    /// <summary>The name line of a History row for a workout with no activities.</summary>
    internal const string HISTORY_NO_EXERCISES = "HistoryNoExercises";

    /// <summary>The text between two names in a list of names.</summary>
    internal const string NAME_SEPARATOR = "NameSeparator";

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

    /// <summary>The primary action while the store saves a set. {0} is the set number.</summary>
    internal const string SAVING_SET = "SavingSet";

    /// <summary>The action that saves an open set. {0} is the set number.</summary>
    internal const string SAVE_SET = "SaveSet";

    /// <summary>The accessible name of the header of an open set, which closes it. {0} is the set number text.</summary>
    internal const string CLOSE_SET_NAME = "CloseSetName";

    /// <summary>The one-line row of the current set while a done set is open. {0} is the set number text.</summary>
    internal const string SET_IN_PROGRESS = "SetInProgress";

    /// <summary>The accessible name of a planned set. {0} is the set number text, {1} the target values.</summary>
    internal const string PLANNED_SET_NAME = "PlannedSetName";
    internal const string CHANGED_FROM = "ChangedFrom";
    internal const string CHANGED_FROM_NONE = "ChangedFromNone";

    /// <summary>The position of the current exercise. {0} is its number, {1} the number of activities.</summary>
    internal const string EXERCISE_POSITION = "ExercisePosition";

    /// <summary>The button that goes to the next activity. {0} is its name.</summary>
    internal const string NEXT_ACTIVITY = "NextActivity";

    /// <summary>The progress of an exercise with targets. {0} is the sets done, {1} the number of targets.</summary>
    internal const string PROGRESS_SETS = "ProgressSets";

    /// <summary>The progress of an exercise with one target. {0} is the sets done, {1} is 1.</summary>
    internal const string PROGRESS_SETS_ONE = "ProgressSetsOne";

    /// <summary>The label of the button that finishes the workout.</summary>
    internal const string FINISH_WORKOUT = "Finish";

    /// <summary>The primary action that saves a corrected set.</summary>
    internal const string SAVE_CORRECTION = "SaveCorrection";

    /// <summary>The title of the inputs while they correct a set. {0} is the set number text.</summary>
    internal const string CORRECTING_SET = "CorrectingSet";

    /// <summary>The status when a typed value is not valid.</summary>
    internal const string STATUS_INVALID_SET = "StatusInvalidSet";

    /// <summary>The status when a command needs an active workout.</summary>
    internal const string STATUS_PAUSED = "StatusPaused";

    /// <summary>The status when typed cardio values need an active workout to be saved.</summary>
    internal const string STATUS_PAUSED_CARDIO = "StatusPausedCardio";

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

    /// <summary>The short visible label of the weight input in a set card. The unit is on the line below.</summary>
    internal const string LABEL_WEIGHT_SHORT = "LabelWeightShort";

    /// <summary>The short visible label of the assistance input in a set card.</summary>
    internal const string LABEL_ASSISTANCE_SHORT = "LabelAssistanceShort";

    /// <summary>The short visible label of the added load input in a set card.</summary>
    internal const string LABEL_ADDED_LOAD_SHORT = "LabelAddedLoadShort";

    /// <summary>The unit line of an optional input in a set card. {0} is the unit symbol.</summary>
    internal const string LABEL_UNIT_OPTIONAL = "LabelUnitOptional";

    /// <summary>The accessible name of a picker choice. {0} is the name.</summary>
    internal const string ADD_ACTIVITY_NAME = "AddActivityName";

    /// <summary>The accessible name of the select action. {0} is the name.</summary>
    internal const string SELECT_ACTIVITY_NAME = "SelectActivityName";

    /// <summary>The accessible name of the button that opens the menu of an activity. {0} is the name.</summary>
    internal const string ACTIONS_NAME = "ActionsName";

    /// <summary>The accessible name of the move up action. {0} is the name.</summary>
    internal const string MOVE_UP_NAME = "MoveUpName";

    /// <summary>The accessible name of the move down action. {0} is the name.</summary>
    internal const string MOVE_DOWN_NAME = "MoveDownName";

    /// <summary>The accessible name of the remove action. {0} is the name.</summary>
    internal const string REMOVE_ACTIVITY_NAME = "RemoveActivityName";

    /// <summary>The accessible name of the edit action of a set. {0} is the set number text, {1} the values.</summary>
    internal const string CORRECT_SET_NAME = "CorrectSetName";

    /// <summary>The accessible name of the delete action of a set. {0} is the set number text.</summary>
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

    /// <summary>The name of the row of the cardio values while they are collapsed.</summary>
    internal const string CARDIO_VALUES_COLLAPSED = "CardioValuesCollapsed";

    /// <summary>The name of the row of the cardio values while they are open.</summary>
    internal const string CARDIO_VALUES_EXPANDED = "CardioValuesExpanded";

    /// <summary>The line under the row of the cardio values when none is recorded.</summary>
    internal const string CARDIO_VALUES_NONE = "CardioValuesNone";

    /// <summary>The line under the row of the cardio values: the distance and the resistance.</summary>
    internal const string CARDIO_VALUES_SUMMARY = "CardioValuesSummary";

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

    /// <summary>The unfinished workout on Train after the process ended. {0} is the time of the last stored entry.</summary>
    internal const string RECOVERY_STOPPED_AT = "RecoveryStoppedAt";

    /// <summary>The unfinished workout on Train after the process ended, when no entry gives the time.</summary>
    internal const string RECOVERY_STOPPED = "RecoveryStopped";

    /// <summary>A gap in which Kynex did not record (R14). {0} is the start, {1} is the end.</summary>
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

    /// <summary>Gets the key of the name of a muscle group.</summary>
    /// <param name="muscle">The muscle group, as the exercise catalog names it.</param>
    /// <returns>For example "Muscle.Chest".</returns>
    internal static string Muscle(string muscle)
    {
        return "Muscle." + muscle;
    }

    /// <summary>The action, and the title of the name sheet, that saves a finished workout as a routine.</summary>
    internal const string SAVE_AS_ROUTINE = "SaveAsRoutine";

    /// <summary>The save button of the name sheet when it saves a finished workout as a routine.</summary>
    internal const string SAVE_ROUTINE = "SaveRoutine";

    /// <summary>The error when the typed routine name is empty.</summary>
    internal const string ROUTINE_NAME_REQUIRED = "RoutineNameRequired";

    /// <summary>The text after Kynex saved a workout as a routine. {0} is the name.</summary>
    internal const string ROUTINE_SAVED = "RoutineSaved";

    /// <summary>The status when a routine command did not apply.</summary>
    internal const string STATUS_ROUTINE_NOT_APPLIED = "StatusRoutineNotApplied";

    /// <summary>The newest finished workout on Train. {0} is the date, {1} is the size.</summary>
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

    /// <summary>The title of the question before a database export.</summary>
    internal const string EXPORT_DATABASE_TITLE = "ExportDatabaseTitle";

    /// <summary>The text of the question: the file is plain and not encrypted.</summary>
    internal const string EXPORT_DATABASE_MESSAGE = "ExportDatabaseMessage";

    /// <summary>The confirm button of the question.</summary>
    internal const string EXPORT_DATABASE_CONFIRM = "ExportDatabaseConfirm";

    /// <summary>The suggested name of a database export. {0} is the date as yyyy-MM-dd.</summary>
    internal const string EXPORT_DATABASE_FILE_NAME = "ExportDatabaseFileName";

    /// <summary>The status after a database export.</summary>
    internal const string EXPORT_DATABASE_DONE = "ExportDatabaseDone";

    /// <summary>The status after a database export that failed.</summary>
    internal const string EXPORT_DATABASE_FAILED = "ExportDatabaseFailed";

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

    /// <summary>The version of the app on Settings. {0} is the version.</summary>
    internal const string ABOUT_VERSION = "AboutVersion";

    /// <summary>The heading of the sets of the last completed workout, under the name of an exercise. {0} is its date.</summary>
    internal const string LAST_TIME = "LastTime";

    /// <summary>A group of equal sets in a row in the "Last time" lines: the count and the values of one set.</summary>
    internal const string LAST_TIME_GROUP = "LastTimeGroup";

    /// <summary>A group of one set in the "Last time" lines: the values of the set.</summary>
    internal const string LAST_TIME_GROUP_ONE = "LastTimeGroupOne";

    /// <summary>The sets of the last time that the line does not show. {0} is their number.</summary>
    internal const string LAST_TIME_MORE = "LastTimeMore";

    /// <summary>The status while a check runs.</summary>
    internal const string UPDATE_CHECKING = "UpdateChecking";

    /// <summary>The status when the installed app is the latest release.</summary>
    internal const string UPDATE_UP_TO_DATE = "UpdateUpToDate";

    /// <summary>The status when a newer release is offered. {0} is its version.</summary>
    internal const string UPDATE_AVAILABLE = "UpdateAvailable";

    /// <summary>The button that downloads and installs the offered release. {0} is its version.</summary>
    internal const string UPDATE_TO = "UpdateTo";

    /// <summary>The download progress. {0} is the percent.</summary>
    internal const string UPDATE_DOWNLOADING = "UpdateDownloading";

    /// <summary>The status after the handoff to the Android installer.</summary>
    internal const string UPDATE_INSTALLING = "UpdateInstalling";

    /// <summary>The failure of a check that the user started.</summary>
    internal const string UPDATE_CHECK_FAILED = "UpdateCheckFailed";

    /// <summary>The failure of the download.</summary>
    internal const string UPDATE_DOWNLOAD_FAILED = "UpdateDownloadFailed";

    /// <summary>The failure when the file does not have the size or digest of the release.</summary>
    internal const string UPDATE_FILE_MISMATCH = "UpdateFileMismatch";

    /// <summary>The failure when the file is not the APK of this app at the offered version.</summary>
    internal const string UPDATE_WRONG_FILE = "UpdateWrongFile";

    /// <summary>The failure when the APK has another signer than the installed app.</summary>
    internal const string UPDATE_WRONG_SIGNER = "UpdateWrongSigner";

    /// <summary>The reason that the update waits for the end of the open workout.</summary>
    internal const string UPDATE_WORKOUT_OPEN = "UpdateWorkoutOpen";

    /// <summary>The request to allow Kynex to install apps.</summary>
    internal const string UPDATE_NEEDS_PERMISSION = "UpdateNeedsPermission";

    /// <summary>The failure of the Android installer.</summary>
    internal const string UPDATE_INSTALL_FAILED = "UpdateInstallFailed";

    /// <summary>The status after the user cancelled the Android installer.</summary>
    internal const string UPDATE_INSTALL_CANCELLED = "UpdateInstallCancelled";

    /// <summary>A point on the time axis of a heart rate chart. {0} is the minutes since the start.</summary>
    internal const string CHART_MINUTES = "ChartMinutes";

    /// <summary>The name of a heart rate chart for a screen reader. {0} is the time that it shows.</summary>
    internal const string HEART_RATE_CHART = "HeartRateChart";

    /// <summary>The name of the zone bar for a screen reader. {0} is the zone, {1} is the number of zones.</summary>
    internal const string ZONE_OF = "ZoneOf";

    /// <summary>The share of the time in a zone. {0} is the percent.</summary>
    internal const string ZONE_SHARE = "ZoneShare";

    /// <summary>The fall of the heart rate since the set ended. {0} is the fall in bpm.</summary>
    internal const string HEART_RATE_DROP = "HeartRateDrop";

    /// <summary>The rise of the heart rate since the set ended. {0} is the rise in bpm.</summary>
    internal const string HEART_RATE_RISE = "HeartRateRise";

    /// <summary>The label of Start for a timed set when no target time is typed.</summary>
    internal const string TIMED_START_NO_TIME = "TimedStartNoTime";

    /// <summary>The primary action that starts a timed set. {0} is the set number, {1} the target time.</summary>
    internal const string TIMED_START = "TimedStart";

    /// <summary>The primary action that stops a running timed set. {0} is the set number.</summary>
    internal const string TIMED_STOP = "TimedStop";

    /// <summary>The primary action during the lead-in, which cancels the timed set. {0} is the set number.</summary>
    internal const string TIMED_CANCEL = "TimedCancel";

    /// <summary>The label of the lead-in before a timed set.</summary>
    internal const string TIMED_GET_READY = "TimedGetReady";

    /// <summary>The label under the remaining time of a timed set.</summary>
    internal const string TIMED_LEFT = "TimedLeft";

    /// <summary>The label under the overtime of a timed set.</summary>
    internal const string TIMED_PAST_TARGET = "TimedPastTarget";

    /// <summary>The label of a timed set that is paused.</summary>
    internal const string TIMED_PAUSED = "TimedPaused";

    /// <summary>The total time of a timed set in overtime. {0} is the time.</summary>
    internal const string TIMED_HELD = "TimedHeld";

    /// <summary>The time past the target. {0} is the time.</summary>
    internal const string TIMED_OVER = "TimedOver";

    /// <summary>The name of the ring for a screen reader. {0} is the seconds.</summary>
    internal const string TIMED_RING_LEFT = "TimedRingLeft";

    /// <summary>The name of the ring with one second left.</summary>
    internal const string TIMED_RING_LEFT_ONE = "TimedRingLeftOne";

    /// <summary>The name of the ring in overtime. {0} is the seconds.</summary>
    internal const string TIMED_RING_OVER = "TimedRingOver";

    /// <summary>The name of the ring one second past the target.</summary>
    internal const string TIMED_RING_OVER_ONE = "TimedRingOverOne";

    /// <summary>The name of the ring during the lead-in. {0} is the seconds.</summary>
    internal const string TIMED_RING_LEAD_IN = "TimedRingLeadIn";

    /// <summary>The name of the ring with one second of lead-in left.</summary>
    internal const string TIMED_RING_LEAD_IN_ONE = "TimedRingLeadInOne";

    /// <summary>The message after the process ended while a timed set ran. {0} is the set number.</summary>
    internal const string TIMED_NOT_SAVED = "TimedNotSaved";

    /// <summary>The lead-in. {0} is the seconds.</summary>
    internal const string LEAD_IN_VALUE = "LeadInValue";

    /// <summary>The label of the newest value on the exercise page. {0} is its date.</summary>
    internal const string EXERCISE_LATEST = "ExerciseLatest";

    /// <summary>The label of the best value on the exercise page. {0} is its date.</summary>
    internal const string EXERCISE_BEST = "ExerciseBest";

    /// <summary>The name of the exercise chart for a screen reader: the metric, the first date and the last date.</summary>
    internal const string EXERCISE_CHART = "ExerciseChart";

    /// <summary>The heading of the best weight for each rep count.</summary>
    internal const string EXERCISE_RECORDS = "ExerciseRecords";

    /// <summary>The heading of the least assistance for each rep count.</summary>
    internal const string EXERCISE_RECORDS_ASSISTED = "ExerciseRecordsAssisted";

    /// <summary>The label of a record: the rep count and the date.</summary>
    internal const string EXERCISE_RECORD = "ExerciseRecord";

    /// <summary>The label of a record of one rep: the count and the date.</summary>
    internal const string EXERCISE_RECORD_ONE = "ExerciseRecordOne";

    /// <summary>The estimated one-rep maximum.</summary>
    internal const string METRIC_ESTIMATED_ONE_REP_MAX = "MetricEstimatedOneRepMax";

    /// <summary>The heaviest weight.</summary>
    internal const string METRIC_TOP_WEIGHT = "MetricTopWeight";

    /// <summary>The volume.</summary>
    internal const string METRIC_VOLUME = "MetricVolume";

    /// <summary>The least assistance.</summary>
    internal const string METRIC_LEAST_ASSISTANCE = "MetricLeastAssistance";

    /// <summary>The most reps in one set.</summary>
    internal const string METRIC_MOST_REPETITIONS = "MetricMostRepetitions";

    /// <summary>The reps of a workout.</summary>
    internal const string METRIC_TOTAL_REPETITIONS = "MetricTotalRepetitions";

    /// <summary>The longest set.</summary>
    internal const string METRIC_LONGEST_DURATION = "MetricLongestDuration";

    /// <summary>The time of all sets of a workout.</summary>
    internal const string METRIC_TOTAL_DURATION = "MetricTotalDuration";

    /// <summary>The text for a metric of the exercise page that no set has.</summary>
    internal const string EXERCISE_NO_VALUE = "ExerciseNoValue";

    /// <summary>What a screen reader says about the name of an exercise in a finished workout.</summary>
    internal const string EXERCISE_OPEN_HELP = "ExerciseOpenHelp";

    /// <summary>What a screen reader says about the name of a cardio activity in a finished workout.</summary>
    internal const string CARDIO_OPEN_HELP = "CardioOpenHelp";

    /// <summary>The text for a metric of the cardio page that no workout has.</summary>
    internal const string CARDIO_NO_VALUE = "CardioNoValue";

    /// <summary>The text in place of the heart rate chart while Kynex reads the sensor data.</summary>
    internal const string CARDIO_LOADING = "CardioLoading";

    /// <summary>The label of the first value on the cardio page. {0} is its date.</summary>
    internal const string CARDIO_FIRST = "CardioFirst";

    /// <summary>A pace for one kilometre. {0} is the time.</summary>
    internal const string PACE_KILOMETRES = "PaceKilometres";

    /// <summary>A pace for one mile. {0} is the time.</summary>
    internal const string PACE_MILES = "PaceMiles";

    /// <summary>The pace.</summary>
    internal const string METRIC_PACE = "MetricPace";

    /// <summary>The distance.</summary>
    internal const string METRIC_DISTANCE = "MetricDistance";

    /// <summary>The active time.</summary>
    internal const string METRIC_TIME = "MetricTime";

    /// <summary>The average heart rate of the sensor.</summary>
    internal const string METRIC_HEART_RATE = "MetricHeartRate";
}

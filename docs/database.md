# Read a Kynex database

Open an exported copy of the database in a SQLite browser. The schema
version is `PRAGMA user_version`. Kynex writes schema 28 at this time.

Start with the [example queries](sql/). Bind the parameters in each header.
All examples use the current revision of completed workouts. A correction
can change past results. The database keeps no earlier version of a set.

## Export database

Settings, Data, Export database writes a plain SQLite copy of the whole
history to a file that the user picks. Kynex asks first, because the file is
not encrypted. The copy comes from `VACUUM INTO` into a temporary file, so
it is consistent and includes the write-ahead log. Kynex checks its
integrity and schema version, copies it to the chosen file and deletes the
temporary file. After a failure the chosen file can be incomplete, and the
app says to delete it. The file holds heart rate data and sensor addresses,
so keep it private. Copying the live database file alone can miss commits in
the write-ahead log.

## Reading the columns

A question mark marks a nullable column. NULL means unknown, absent or
inapplicable. IDs are stable text identifiers. Join session_id to
workout_session.id and activity_id to the matching strength activity id.
Ordinal gives order within the parent. Strength and cardio share that order.
Flags use 1 for true. Times ending in _utc are ISO 8601 UTC text with
fractional seconds. Durations use whole seconds unless marked as ticks
(100 ns). Weight is invariant decimal text in kg. Cast to NUMERIC before
sorting or calculating. Distance is in metres. Heart rate is in bpm.

Use the first active start plus utc_offset_minutes for the local workout
date. The offset stays fixed across midnight and daylight saving changes.
Older rows lack the offset. The app uses the device zone then. The examples
use the saved offset and UTC when it is missing, because a browser cannot
recover the original zone.

## Workouts

- **workout_session** (id, state, revision, notes?, utc_offset_minutes?).
  At most one active or paused session. Exclude draft, discarded and open
  sessions from history. Revision starts at 1 and increases on correction.
- **session_active_period** (session_id, ordinal, started_utc, ended_utc?).
  Start or resume opens a period. Pause or finish closes it. Sum closed
  intervals for active time, including time between sets.
- **session_activity** (id, session_id, ordinal, exercise_name,
  measurement_form, exercise_id?, builtin_key?, routine_rest_seconds?).
  The name and form are historical snapshots. Join builtin_key to
  builtin_exercise.builtin_key or exercise_id to builtin_exercise.exercise_id.
  Custom IDs join custom_exercise.id. Legacy snapshots may have only a name.
  Routine rest is the optional plan override.
- **working_set** (id, activity_id, ordinal, weight_kilograms?, repetitions?,
  duration_seconds?, completed_utc, warmup, rest_seconds?). The form selects
  the entered measurements. Assisted weight means assistance. Exclude
  warmup = 1 for working volume. Completion records acknowledgement.
  A historical addition can use the workout end. Time between completions
  includes effort and pauses. It cannot measure rest.
  Since schema 24, rest_seconds records the initial timer duration, even
  if adjusted or skipped later. NULL means no recorded timer, including
  all older sets. Zero means a configured zero duration.
- **session_rest** (session_id, activity_id, started_utc, duration_seconds).
  The current timer changes on adjustment and disappears on finish.
- **timed_set_marker** (session_id, activity_id, set_number). Since schema 27.
  Marks a timed set that started in an open session. Kynex removes it when
  the set is saved, stopped, finished or discarded. A row in an open session
  that no timer runs means that the process ended before the set was saved.
  It never holds the ticking time. A backup does not carry it.
- **session_target** (activity_id, ordinal, weight_kilograms?, repetitions?,
  duration_seconds?). Planned values copied into a workout.
- **session_cardio** (id, session_id, ordinal, cardio_type, distance_metres?,
  resistance_level?, average_heart_rate_bpm?, peak_heart_rate_bpm?,
  started_utc?, stopped_utc?). Distance, machine level and both heart rates
  are user entries. A missing start means no timed period. A missing stop
  after a start means still running. Intersect the interval with active
  periods before calculating pace.
- **workout_tombstone** (session_id, revision, deleted_utc). Records deletion.
  A trigger blocks reuse of a deleted workout ID.

## Exercises and plans

- **builtin_exercise** (builtin_key, exercise_id, name, measurement_form).
  Stable key, unique ID, English name and form shipped with the app.
- **builtin_muscle** (builtin_key, muscle). One row per primary group.
  Join by key. Equal volume shares are an analysis choice.
- **custom_exercise** (id, name, measurement_form, archived). User library.
  Archived exercises remain available for history.
- **favorite_exercise** (exercise_id). One favorite per built-in or custom ID.
- **routine** (id, name). Parent of routine activities by routine_id.
- **routine_activity** (id, routine_id, ordinal, exercise_name,
  measurement_form, exercise_id?, builtin_key?, rest_seconds?). Planned
  strength snapshot with optional rest override.
- **routine_target** (activity_id, ordinal, weight_kilograms?, repetitions?,
  duration_seconds?). Planned set for routine_activity.id.
- **routine_cardio** (id, routine_id, ordinal, cardio_type). Planned cardio.
- **exercise_rest** (exercise_id, rest_seconds). Exercise timer default.
- **exercise_timer** (exercise_id, overtime). Since schema 27. Overtime 1
  means that the timed sets of the exercise count on past the target until
  Stop. No row means 0.
- **training_setting** (id, rest_seconds?, lead_in_seconds?, timer_alert?). Global rest
  default. Routine overrides exercise, then global, then the shipped default.
  Since schema 27, lead_in_seconds is the countdown before a timed set: 0, 3,
  5 or 10. NULL means the shipped 3 s, and the rest default can be NULL too.
  Since schema 28, timer_alert is the setting Timer alerts: `sound-and-vibration`,
  `vibration` or `off`. NULL means the shipped `sound-and-vibration`. The column
  has no CHECK, although SQLite allows one on an added column. Kynex checks the
  text when it reads it and reads a text that it does not know as NULL.
- **display_setting** (id, weight_unit, distance_unit). Display preferences
  leave stored units unchanged.

## Sensor observations and derived data

- **heart_rate_sensor** (address, name). Known devices by Bluetooth address.
- **preferred_sensor** (id, address). Selected sensor by address.
- **heart_rate_entry** (session_id, sequence, kind, sensor_address?,
  received_utc, received_elapsed_ticks, beats_per_minute?, contact?).
  Sequence gives receipt order. Only samples carry raw bpm and contact.
  Events can lack a sensor. Disconnection, stale data and interruption
  signal gaps. Never assume continuous coverage. Triggers reject updates
  and require a workout tombstone before deletion.
  The phone timestamps receipt, not the heartbeat. Android anchors the
  process clock to UTC once and adds elapsed realtime including sleep.
  Wall clock changes take effect on a new process. Elapsed ticks use the
  boot clock and cannot span a reboot.
- **heart_rate_zone_setting** (id, age?, maximum_bpm?, percent_0 through
  percent_5). User inputs for six zone boundaries. Age is in years.
- **session_zone_view** (session_id, revision, source, maximum_bpm?,
  boundary_0 through boundary_5 nullable, created_utc). Frozen zone
  definitions in bpm. Use the latest revision after recalculation.
  Unconfigured zones can lack a maximum and boundaries.
- **heart_rate_summary** (session_id, session_revision, zone_revision,
  eligible_ticks, covered_ticks, coverage_percent, average_bpm?, peak_bpm?,
  zone_state, zone_1_ticks through zone_5_ticks, out_of_range_ticks).
  Optional derived cache. Trust only matching workout and latest zone
  revisions (-1 for no zone view). Coverage and average are decimal text.
  Missing rates mean insufficient data. Restore clears this cache.

## Restore and legacy records

- **restore_marker** (id, restore_id, mode, restored_utc). Last installed
  restore, used to recover from interruption.
- **store_installation** (id, installation_id). Legacy. Kynex no longer
  writes or reads it. It can hold the identifier of an earlier installation.
- **health_import** (origin_package, record_kind, record_id, app_label?,
  start_utc, end_utc, utc_offset_minutes?, exercise_type, last_modified_utc).
  External records with source identity, separate from local workouts.
- **health_export** (session_id, exported_revision, heart_rate_records,
  deleted). Last export state per workout.
- **health_queue** (session_id, operation, revision, attempts,
  next_attempt_utc?, last_failure, terminal). Pending or failed sync work.
- **health_sync_state** (id, connected_utc?, change_token?, history_limited).
  Connection and incremental sync cursor.

The four health tables preserve prior data after Health Connect removal.
That removal ends writes, so the tables only hold what earlier versions
wrote. Migration 22 dropped the weekly schedule and reminder tables.

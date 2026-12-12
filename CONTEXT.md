# Kynex domain language

These terms come from the approved Kynex v0.6 specification. The code uses the same names.

## Language

### Training

**Workout session**: One historical training occurrence. It has a session state, active periods and activities.
_Avoid_: workout log, training session

**Session state**: The lifecycle state of a workout session: draft, active, paused, completed or discarded.

**Open session**: A workout session that is active or paused. Kynex has at most one open session.

**Active time**: The sum of the periods in which a workout session was active. Paused time is not active time.

**Local date**: The date of the start of a workout session in its zone. The zone is the zone of the device when that zone gave the stored UTC offset at the start. Else it is the fixed stored offset. History groups workout sessions by local date. A workout session across midnight is on the date of its start. A workout session with no stored offset uses the zone of the device.

**Correction**: A change to a completed workout session: its date and times, its notes, its activities, its sets or its cardio values. Each correction is one transaction and adds 1 to the revision. Kynex refuses a correction of a session that is not completed. A typed time is read in the zone of the local date. A time that a daylight saving change skips moves later by the skipped time. A time that the clock shows twice is the first of the two.

**Revision**: The number of the version of a workout session. It is 1 when the session starts, and each correction adds 1. A sync and a backup compare revisions.

**Tombstone**: The record of a deleted workout session. It has the identifier, the next revision and the delete time, and no health data. Kynex never uses a deleted identifier again.

**Notes**: The free text of a workout session, at most 2000 characters. Kynex removes the spaces at the start and the end. Text with only spaces is no notes.

**Activity**: A strength exercise or a cardio block in a workout session.

**Set**: One recorded strength effort.

**Working set**: A set that counts toward training: a set that is not a warm-up set. It has the values of the measurement form of its activity.

**Warm-up set**: A set that the user marks as a warm-up when they record it. Kynex keeps it in the workout session and shows it as a warm-up. It adds no lifted volume, no personal record and no trend point. A correction of its values keeps the mark.

**Measurement form**: The values that a set records: weight and reps, reps, assisted reps, duration, weight and duration, or bodyweight. A bodyweight set has reps and an optional added load.
_Avoid_: tracking type, set type

**Canonical unit**: The unit in which Kynex stores a value: kilograms for a weight and whole seconds for a duration. The display unit does not change the stored value.

**Display unit**: The unit in which Kynex shows and reads a value: kilograms for a weight and kilometres for a distance. The app has no unit choice, by the owner decision of 2026-12-12 in issue #111. The approved specification still allows a choice (P-001). Kynex converts a typed value to the canonical unit before it stores it.

**Acknowledged set**: A set that a durable local transaction committed. Kynex tells the user that the set is saved only after this commit.

**Cardio entry**: The values of one cardio block: its cardio type, and an optional distance, resistance, average heart rate and peak heart rate. A value that the user did not give stays absent. Kynex never stores it as zero.

**Cardio activity**: An activity with a cardio entry. It has no exercise, no sets and no targets. It shares the activity order with the strength activities. A repeat copies its cardio type with no values. A routine can hold cardio activities, and a saved routine copies them.

**Cardio period**: The own start and stop of a cardio activity in its session. The user starts it once and stops it once. Completing or discarding the session stops a cardio activity that runs. Its elapsed time includes paused session time. Its active time is only the part in which the session was active.

**Rest timer**: The countdown after an acknowledged set. It keeps the activity, the start and the duration. The remaining time is the duration minus the active session time since the start, so a pause freezes it. The user can add or take away time, which changes only the current rest, or skip it. The next set ends it and starts a new one. Kynex writes it only at these changes, never while it counts down.
_Avoid_: rest countdown, interval

**Rest default**: The duration of a new rest timer. Kynex takes the override of the routine activity first, then the override of the exercise, then the global default. The global default is 90 seconds until the user changes it. A workout from a routine keeps a copy of the routine activity override.

**Cardio type**: The kind of cardio: indoor cycling, running, walking or generic cardio.

**Distance**: A cardio distance in whole metres. The display unit does not change the stored value.

**Resistance**: A cardio resistance level as the machine shows it. It has no unit.

**Heart rate summary**: The average and peak heart rate of a cardio activity, in whole bpm from 20 to 300. The user enters them. They need no sensor.

**Monotonic clock**: The clock of one process. It reads the device clock once. Then it moves only with the monotonic time. A change of the device clock while the app runs does not move a timer. Kynex never stores its anchor. Its monotonic time must also count the time in which the device sleeps.

### Exercise catalog

**Exercise**: A catalog definition with a name and a measurement form. An activity starts from an exercise.
_Avoid_: movement, lift

**Built-in exercise**: An exercise that Kynex ships. It has a stable identifier and a stable key. Only an app update changes it.

**Custom exercise**: An exercise that the user creates.

**Archived exercise**: A custom exercise that the user removed. Kynex keeps it for history, backup and the routines that have it, but does not offer it from the catalog for a new activity. An archived exercise does not stop a command that copies the exercise snapshot. These commands are a start from a routine, a repeat and a save as a routine.
_Avoid_: deleted exercise

**Favorite**: An exercise that the user marked to find it quickly.

**Recent exercise**: An exercise of an activity in a session that was not discarded. The newest use comes first.

**Exercise snapshot**: The identifier, the built-in key, the name and the measurement form of an exercise when the user added it to a session. History reads the snapshot, so a later catalog change does not change a recorded workout. The stored name of a built-in exercise is English and never changes.

**Shown name**: The name that the UI shows for an exercise. A built-in exercise has its shown name in a string resource that its built-in key selects, so a locale can translate it. A custom exercise shows the name that the user gave. The exercise picker searches and orders by the shown name. When no resource has the key, the UI shows the stored name.

### Routines

**Routine**: A reusable workout definition. It has a name and ordered routine activities, strength and cardio. A routine is separate from each workout session: a change to one never changes the other. A delete of a routine removes its activities and targets, and never changes a workout. Kynex refuses to delete a routine that the weekly schedule plans.
_Avoid_: plan, program

**Routine activity**: An activity in a routine. A strength routine activity has an exercise snapshot and targets. A cardio routine activity has a cardio type and no values, targets or rest. Both share one order. A workout from the routine gets the activities in that order, and a cardio activity has no values and has not started.

**Free workout**: A workout session that starts with no activities. The user adds each activity.

**Repeat**: A new workout session that starts from a completed session. It gets the activities in order, and the values of their recorded sets as targets. The completed session does not change.
_Avoid_: copy, clone

**Target**: A proposed set of a routine activity or a session activity. It has the values of the measurement form of its activity. A workout from a routine gets a copy of the routine targets. A repeat, or a routine saved from a workout, gets the values of the recorded sets as targets. A workout offers each target as a starting value. The user can record other values, and the target stays.
_Avoid_: goal, planned set

### Heart rate

**Heart rate sensor**: A peripheral that sends heart rate through the standard Bluetooth Heart Rate Service. Kynex knows it by its address and its advertised name.

**Preferred sensor**: The heart rate sensor that a workout connects to when it starts. The user selects it. A selection during a workout also changes the preferred sensor.

**Heart rate ledger**: The ordered heart rate entries of one workout session. Each entry has the phone receipt time. Kynex only adds entries. It never changes or removes one, and a set edit or a correction does not change the ledger. Only the delete of its workout session removes the ledger.

**Inclusion window**: The heart rate samples of the ledger whose receipt time is inside an active period of the workout session. A corrected time moves the inclusion window, not the samples.

**Heart rate sample**: A ledger entry with the raw value of one Heart Rate Measurement notification, the sensor contact and the sensor.

**Sensor event**: A ledger entry that marks a change of the capture: connected, disconnected, reconnecting, stale, permission denied, Bluetooth off, source changed, stopped or interrupted. A gap in the samples always has a sensor event before it, or an interruption after it.

**Interruption**: A sensor event for a recording that ended with no stop, for example because the process ended. Kynex writes it when the recording of the open session starts again. The gap runs from the entry before it to the interruption. Kynex never fills it.

**Recording service**: The Android foreground service that keeps the recording of the open session alive while the screen is off. It shows the workout notification. It runs only while a session is open, and it does not start again on its own after the process ended.

**Recovery**: The offer at the next launch for an open session that nothing records. Kynex offers Resume, Finish and Discard. Resume starts the recording again and writes an interruption. Finish and Discard need a confirmation.

**Stale value**: The state when a connected sensor sent no sample for 5 s. Kynex shows no number for a stale value.

### Schedule

**Weekly schedule**: The assignments of routines to weekdays, and the switch of the reminders. It is separate from the routines and from the workout sessions. A change of the schedule never changes either one.
_Avoid_: calendar, program

**Schedule assignment**: One routine on one weekday, with an optional reminder time. A routine can be on more than one weekday, but only once on each. Moving it to another weekday keeps its identifier.

**Occurrence**: The date of a schedule assignment, which is a local date with the weekday of the assignment. The next occurrence is today when today has the weekday, else the next such date. An occurrence is done when a completed workout started on its local date.

**Skipped occurrence**: An occurrence that the user skipped. The skip belongs to the date. Moving the assignment to another weekday clears its skips. The user can take a skip back.

**Reminder**: A local notification for an occurrence, at the reminder time of its assignment. Reminders are off until the user turns them on. Kynex shows no reminder for a skipped occurrence, for a done occurrence, or while a workout is open.

**Reminder decision**: What Kynex stored for one occurrence when its reminder was due. It is one of six kinds: shown, blocked, workout open, completed, too late or already past. A decision of "too late" means the reminder came after the late tolerance, so Kynex dropped it and logged a warning. A decision of "already past" means the user set a reminder time that had passed already, so Kynex never armed it and logged no loss. Kynex stores the decision before it shows the notification, so one occurrence never alerts twice. Kynex keeps a decision for 14 days.

**Late tolerance**: How late a reminder can still show after an alarm, a restart or a change of the clock. It is 70 minutes, because Android can delay an inexact alarm by up to 60 minutes. A later reminder is dropped and not shown.

### Progress

**Lifted volume**: The load of the working sets of completed workout sessions, in kg x reps. A weight and reps set gives the weight times the reps. A bodyweight set gives only its added load times the reps. An assisted set and a duration set give 0. Kynex never adds a body weight that the user did not enter.

**Muscle share**: The part of the lifted volume of an exercise that each of its primary muscle groups gets. The groups share the volume equally. A custom exercise has no muscle group, so its volume is unassigned.

**Muscle trend**: The lifted volume of one muscle group in each workout session of the period that has lifted volume. A workout session that trained only other muscle groups gives 0.

**Personal record**: The best working set of an exercise in all completed workout sessions. The period filter does not change it. Weight and reps: the heaviest load for each rep count. Assisted reps: the least assistance for each rep count. Reps and bodyweight: the most reps. Duration: the longest duration. Weight and duration: the heaviest load. A tie goes to the set that was completed first, then to the lower session identifier, then to the earlier activity and set. A deleted workout session or a removed set gives the record to the next best set.
_Avoid_: PR, best

**Coverage**: The part of the active time of a workout session that valid heart rate samples cover. A valid sample covers the time to the next ledger entry, at most 5 s, and never past the end of its active period. When the coverage is zero, the average, the peak and the zone times are Unavailable.

**Zone settings**: The age, the maximum heart rate and the six zone limits in percent of the maximum. An entered maximum comes before the estimate of 220 minus the age. With no age and no maximum, the zones are not configured. The zones are a rough estimate, not a medical threshold.

**Zone snapshot**: The zone boundaries in bpm that a workout session freezes from the zone settings when it starts. A later change of the zone settings applies only to later workout sessions.

**Derived zone view**: A zone snapshot that the user adds to a completed workout session with "Recalculate using current zones". It has the next revision number of the views, and the newest view shows. It never changes the heart rate ledger, the workout session or the snapshot of the start.

### Health Connect

**Health Connect sync**: The background work that writes the completed workout sessions of Kynex to Health Connect and reads the exercise sessions of other apps. A local command never waits for it and never fails because of it.

**Kynex-owned record**: A Health Connect record that Kynex wrote for one of its workout sessions: an exercise session or a heart rate record. Kynex changes and deletes only these records.

**Client record ID**: The stable identifier of a Kynex-owned record in Health Connect. It comes from the identifier of the workout session. Its version is the revision, so Health Connect keeps one record for each identifier.

**Ownership mapping**: The stored link from a workout session to its Kynex-owned records. It keeps the last revision that Health Connect confirmed and the number of heart rate records.

**Sync queue**: The stored list of the workout sessions that Health Connect does not have in their current revision or deletion. Each entry keeps its attempts, its next attempt time and its last failure category. The queue survives a restart.

**Projection**: The read-only copy of an exercise session of another app. It keeps the origin app and the time, with no heart rate. History shows it with its origin, and Kynex never changes it.

**Change token**: The point in the change log of Health Connect after which Kynex reads the next changes of exercise sessions.

**Limited history**: The state after an expired change token. Kynex reads the sessions of the last 30 days again. History says that older sessions of other apps can be missing or out of date.

### Backup

**Backup file**: A file with the complete local history of Kynex. It has the completed workout sessions with their heart rate ledgers and derived zone views, and the tombstones. It also has the routines, the custom exercises, the favorites, the rest defaults, the display units, the zone settings and the weekly schedule. It has no device state, such as an open session, the preferred sensor or the Health Connect sync state. The user saves it and picks its place. It can have a password.
_Avoid_: export, archive

**Restore preview**: What a restore changes, shown before any change. It has the date and the counts of the backup file, and the additions, identical records, conflicts and deletions. The user can cancel with no change.

**Merge**: A restore that adds the records of a backup file and keeps each record on the phone. It never infers a delete. A workout session that the phone deleted does not come back.

**Replace**: A restore that makes the backup file the complete local history. The phone loses each record that the file does not have. A completed workout session that the file does not have gets a tombstone. Replace needs a confirmation.

**Conflict**: A record that has the same identifier on the phone and in the backup file, with other content. The user chooses Keep local, Use backup or Keep both before the restore. Keep both gives the copy from the backup file new identifiers. The settings and the weekly schedule offer only Keep local and Use backup.

**Rollback snapshot**: The copy of the store that a restore makes before it changes the store. When the restore fails or stops, Kynex copies the snapshot back, so the store is never partly restored.

**System backup**: The Android backup of the workout store to the Google account or to a new phone. Android copies only the store, and the cloud backup runs only with end-to-end encryption. It keeps at most 25 MB for each app, so a backup file is the fallback. A store from another installation gets its Health Connect sync state reset.

### Brand

**Brand asset**: A source-controlled vector file of the Kynex identity: the logo, the launcher icon or the notification icon. The owner reviews each one alone.

**Launcher icon**: The adaptive icon of the app. It has a background layer, a foreground layer and a monochrome layer for the themed icon. The foreground stays inside the 66 dp safe zone of the 108 dp grid.

**Notification icon**: The small icon of a notification. It has one color, because Android reads only its alpha.

### Release management

**Stable release**: A public GitHub release of `daniel-kindl/kynex` that is not a draft or a pre-release, with the tag `v` and a stable version.
_Avoid_: build, drop

**Update manifest**: The signed canonical JSON asset of a stable release. It names the APK, its size, its SHA-256, the signing certificate, the version, the minimum SDK and the ABIs.

**Revocation ledger**: The signed list of revoked versions and APK hashes. The live ledger is a file on `main`. Each stable release also has a copy.
_Avoid_: blocklist

**Release environment**: The protected GitHub environment that holds the APK signing secrets and the metadata key. Only the sign job of the release workflow uses it, and it waits for the owner's approval.

**Draft release**: A release that is not published yet. Only people with write access to the repository can see it. Kynex ignores it. The release workflow does not create one. It publishes a stable release after the release check passes.

**Trusted sequence**: The highest manifest or ledger sequence that Kynex accepted. Kynex refuses a lower one as a replay.

**Update check**: One read of the releases and the revocation ledger that gives an update status. It never downloads or installs an APK.

**Update candidate**: The newest stable release that passes every check of the update check.

**Update download**: The transfer of the APK of the update candidate that the user asked for with Download. A check never starts it.

**Partial download**: The bytes of an update download that Kynex has written but not verified. A later run resumes it, unless the user cancels it or it is older than 7 days.

**Pending APK**: The one downloaded APK whose size and SHA-256 match the signed manifest. It waits for the installation. Kynex keeps at most one.

**Install guard**: The checks that Kynex runs after a tap on Install update and before it hands the pending APK to the Android installer. A failed check stops the installation and changes no data.

**Recovery copy**: The verified copy of the workout store that Kynex makes before the first schema step after an update. It stays until a later update completes its steps and makes a new one.
_Avoid_: backup (a backup is a file that the user saves)

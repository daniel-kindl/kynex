# Kynex specification

This is the only current specification of Kynex. It replaces v0.5 and the
v0.6 planning baseline in issue #5. Their full text stays in Git history.
Column-level facts of the database are in [the database guide](../database.md).

## 1. Purpose

Kynex is the workout logger that you barely notice using. It is a personal,
local-first Android app for strength and cardio training.

- Logging is the product. The user trains, records each set in a second or
  two and puts the phone away.
- The data is the long-term asset. Years later, the owner opens the database
  with ordinary tools and answers questions that nobody planned for.
- Visualization reads the same data. A workout shows the heart rate zone
  and a short trend, the history shows the heart rate over time, and an
  exercise shows its progress. Wider analysis comes later.

The primary user is the owner. Kynex has no account, no server and no
subscription, and it works without a network for as long as Android runs it.
Only the updater uses the network.

## 2. Principles

1. Fewer features, each one exceptional. A feature, screen, dependency or
   abstraction must serve logging or the data.
2. One hand, little typing, little navigation. Defaults come from the last
   time, from the routine or from the settings. Kynex never records a value
   that the user did not confirm.
3. A confirmed action is durable. Kynex tells the user that a set is saved
   only after the database commit.
4. Raw observations stay raw. Kynex stores what it observed or what the user
   entered, and says which one it is. It derives the rest when it needs it.
   It never fabricates a measurement or fills a gap.
5. Boring technology, direct code, small modules. Delete before reorganizing.

## 3. Scope

### In scope

- Strength, cardio and mixed workouts.
- Built-in and custom exercises. Saved routines. Free workouts. Repeat of a
  completed workout.
- Starting values from the previous workout or the routine targets.
- Automatic rest timer after each set, adjustable while it runs.
- One preferred standard Bluetooth LE heart rate sensor, automatic
  reconnection and a continuous heart rate ledger, also with the screen off.
- A workout notification with pause, resume and the route back to the app.
- History, workout detail, simple per-workout summaries and correction of
  completed workouts.
- A page for each strength exercise with its progress and its best sets.
- A page for each cardio type with its pace or time, distance and heart rate.
- The working sets of each muscle in a week.
- Crash and process-death recovery of the open workout.
- Manual backup and restore, with optional password encryption.
- A database snapshot that the user saves outside the app.
- Dark-mode-first Android UI.
- An in-app updater: a check for a newer GitHub Release, the download of its
  APK and the handoff to the Android installer.

### Removed

These features were built and are now removed, with their code, tests,
permissions and docs:

- Weekly schedule and workout reminders. Migration 22 drops their tables.
- The first in-app updater: update checks, signed update manifests,
  revocation ledger, resumable download and install. R20 to R23 replace it
  with a smaller design.
- Health Connect export and import. The `health_*` tables stay untouched in
  existing databases, so imported records are not lost. Kynex no longer
  writes or shows them.
- The Progress screen: charts, personal records, muscle volume, cardio
  comparisons. The SQL examples in [docs/sql](../sql/) answer these
  questions from the database. The exercise page (R11) answers the questions
  about one exercise again, and the cardio page (R11) those about one cardio
  type. The sets per muscle (R11) show each week. None has a tab of its own.

### Deferred

Not now, and no code is kept for them:

- Signed update manifests, a revocation ledger, release notes in the app,
  a resumable download and a scheduled check in the background. The
  updater of R20 to R23 has none of them.
- Analytics screens and charts beyond the exercise page, the cardio page and
  the sets per muscle (R11). Health Connect. Cloud sync. An API server.
- Other platforms. Translations. Extensive customization.
- Merge of divergent backups beyond the current restore.
- RPE or RIR entry. Set types beyond warm-up.

### Non-goals

GPS and routes, a watch app, social features, coaching, gamification,
calorie or readiness estimates, accounts, ads and telemetry.

## 4. Core journeys

Each journey states its target. The verification section says how each is
proved.

| ID | Journey | Target |
| --- | --- | --- |
| J1 | Start a saved routine | The app opens on Train. Start on the routine: 1 tap. |
| J2 | Start a free workout and add an exercise | Start free workout, Add exercise, a recent exercise: 3 taps. No keyboard. |
| J3 | Log a set with the offered values | 1 tap on Complete set. The rest timer starts. The next set offers the same values. |
| J4 | Log a set with a changed weight or reps | Steppers next to the values, no extra screen, no keyboard needed. |
| J5 | Cardio | Start, then Stop. Distance, resistance and heart rate values are optional. |
| J6 | Resume after the app or phone stopped | The next launch offers Resume, Finish or Discard of the open workout. |
| J7 | Finish | Finish, then confirm. No questionnaire. |
| J8 | Correct an old workout | History, workout, Edit. |
| J9 | Back up and restore | Settings, Backup. Restore shows a preview first. |
| J10 | Take the data out | Settings, Export database, Export, Save: a SQLite file in a folder the user picks. |
| J11 | Update Kynex | Settings, Update to X.Y.Z, then confirm in the Android installer. |

## 5. Functional requirements

Required behavior. Each requirement has acceptance criteria that a test or a
device check can prove.

### Workouts

- **R1. One open workout.** At most one workout is active or paused. A start
  while one is open goes to the open one.
  AC: a second start does not create a session (database test).
- **R2. Lifecycle.** A workout is active, paused, completed or discarded.
  Pause and resume close and open active periods. Active time excludes paused
  time.
  AC: invalid transitions are refused. Active time equals the sum of the
  periods (unit test).
- **R3. Durable sets.** A completed set is committed in one transaction before
  the UI shows it as saved.
  AC: after the process is killed, every set the UI showed as saved is in
  the database (integration test, device check).
- **R4. Measurement forms.** A set records the values of its exercise form.
  The forms are weight and reps, reps, assisted reps, duration, weight and
  duration, and bodyweight with optional added load. A warm-up mark excludes
  the set from working volume.
  AC: each form accepts its valid values and refuses the others (unit test).
- **R5. Starting values.** The set inputs start from the routine targets.
  An exercise added without targets gets targets from the last completed
  workout with that exercise: its working sets. Kynex matches by exercise
  id, else built-in key, else name and form. Warm-ups are not copied. The active
  workout shows them as "Last time". A changed value carries forward, because
  people rarely go back down during a workout. The rule is per field: weight,
  repetitions and duration. Each field has its own
  reference B. A field that the user changed from the offered value, and
  that reads, takes B from the current entry. Every other field takes B from
  the last logged working set. An unchanged offer is never a reference, and one
  unreadable field does not hide the others. A warm-up is never a reference.
  T_B is the target at the position of B, which is the number of sets
  logged before it. A later target takes the value of B for a field only when
  its own value of that field equals the field of T_B. Else it keeps its own
  value. So a uniform plan carries fully, and a pyramid keeps its steps. If B
  has no target at its position, nothing carries. The next set then offers the
  set before, else the last target. The planned rows follow the entry at once,
  before the save. A changed input is outlined until the set is saved, and its
  help text says "Changed from" with the offered value. A correction or a delete
  of a done set offers the start again for an unchanged entry. It keeps a real
  draft. A starting value is not a recorded value.
  AC: an unconfirmed starting value is never stored as a set. The targets
  come from the newest completed workout (view-model and store tests). Take
  three targets of 100 kg × 5. A change to 102.5 kg shows 102.5 kg × 5 in both
  planned rows before the save. The next set then opens with 102.5 kg × 5.
  Targets of 100, 110 and 120 kg keep their steps. With 100, 110 and 100 kg, a
  saved 105 kg still shows in the third set while the second is untouched. A warm-up and a set beyond
  the targets carry nothing. A changed input has the outline and the help text,
  and both go away after the save (`SetCarryForwardTests`,
  `ActiveCarryForwardTests`, `ActiveSetLogViewTests`).
- **R6. Rest timer.** A completed set starts a rest timer: the routine
  override, else the exercise override, else the global default (90 s).
  The user adds or removes time or skips. Pause freezes it. It survives a
  restart. Kynex writes it only at these changes, never per second. Each set
  stores the initial duration of the timer it started. When the time is
  over, the rest strip says that the rest is over for 10 s, and then it
  hides. The rest gives the alerts of R24: ticks at 3, 2 and 1 s before its
  end, then the long vibration and a tone. A rest that is over when a screen
  or the process starts gives no alert. A rest that ended more than 10 s before
  a check gives no late alert. Adding time to a rest arms its alerts
  again for the new end.
  AC: remaining time is correct after pause, resume and restart (unit and
  integration tests).
  AC: a rest ticks at 3, 2 and 1 s and ends with one alert, also when a late
  check skips the ticks. A pause, a skip and the setting Off give none (unit
  tests).
- **R7. Cardio.** A cardio activity has a type: indoor cycling, running,
  walking or generic. It has its own start and stop. The user can enter a
  distance, a resistance, and an average and peak heart rate. An absent
  value stays absent, never zero.
  AC: a cardio activity completes with no optional value and no sensor
  (integration test).
  AC: after Stop, the primary action is Next with the name of the next
  activity that is not done. Without a later one, it names an earlier
  cardio block that is not done. With none left, it is Finish workout,
  with the question of the workout sheet. Typed values survive Pause and Resume. Next, Finish, another
  activity and a new activity save them first. A value that is not valid
  keeps the user on the activity (screen test).
  AC: distance and resistance are one collapsed row until Stop, and open
  after Stop (screen test).
- **R8. Edits during the workout.** The user adds, removes, reorders and
  corrects activities and sets. The heart rate ledger does not change.
  AC: each edit persists and the ledger is unchanged (integration test).
- **R9. Corrections.** A completed workout can be corrected: times, notes,
  activities, sets, cardio values. Each correction is one transaction and
  increases the revision. A correction never changes a heart rate entry.
  AC: a corrected time changes the active periods, not the ledger
  (integration test).
- **R10. Delete.** Deleting a completed workout needs confirmation and
  leaves a tombstone. A deleted identifier is never used again.
  AC: delete and restore tests.

### Library

- **R11. Exercises.** The built-in catalog has stable keys, names, forms and
  primary muscle groups. It is also stored in the database. A custom
  exercise has a name and a form. Archiving hides it from new activities
  and keeps history.
  The name of a strength exercise in the workout detail and in the summary
  opens its page. The page shows one metric at a time, with one value for
  each completed workout. It gives the latest value, the best value and a
  chart. The form sets the metrics. Weight and reps: estimated one-rep
  maximum, top weight and volume. Assisted reps: least assistance and total
  reps. Reps and bodyweight: most reps in a set and total reps. Duration:
  longest set and total time. Weight and duration: top weight and longest
  set. The estimate uses the Epley formula, weight × (1 + reps / 30), on sets
  of 12 reps or fewer. One rep is its own maximum. The page calls
  it "Est. 1RM". Below the chart is the best weight for each rep count that the
  user did, with its date. Assisted reps show the least assistance. A
  bodyweight exercise lists only sets with an added load. Warm-up sets do not
  count. Kynex derives each value from the stored sets when the page opens
  and stores none.
  AC: the stored catalog equals the code catalog (drift test).
  AC: each metric and each record equals a hand-calculated value, and the
  earliest set wins a tie (unit test).
  AC: an open, a discarded and a deleted workout and a warm-up set add nothing
  (store test).
  AC: the page fits 320 dp with 200% text and the chart has a name (view test).
  AC: Back returns the focus to the name of the exercise (view test).
  The name of a cardio activity in the workout detail and in the summary opens
  the page of its type. The page shows one metric at a time, with one value for
  each completed workout, as the exercise page does. Running and walking: pace,
  distance and heart rate. Indoor cycling and other cardio: time, distance and
  heart rate. All activities of the type in a workout count together. A pause
  does not count as time. The pace uses only the activities with a time and a
  distance. The heart rate is the average of the sensor inside the activities, by
  HR-001. An average that the user typed does not count. A workout without the
  value has no point. The page gives the latest and the best value, and the first
  value for the heart rate. It starts with the first metric that has a value.
  Kynex reads the sensor data only when the page shows the heart rate, so the
  page opens at once.
  AC: each metric equals a hand-calculated value, also with a pause and with two
  activities of the type (unit test).
  AC: an open, a discarded and a deleted workout add nothing (store test).
  AC: a slow or a failed read of the sensor data keeps the other metrics
  (screen test).
  AC: the page fits 320 dp with 200% text and the chart has a name (view test).
  AC: Back returns the focus to the name of the activity (view test).
  A button next to the title of History opens the sets per muscle. The page shows the
  working sets of each muscle group in one week, the most first, also a group
  with none. It opens on the week of today and goes back to the week of the
  first workout. A week starts on Monday. A workout is in the week of its local
  start date, as in History. A set counts once for each primary muscle of its
  exercise, in every form. A warm-up set and a custom exercise do not count.
  AC: each count and each week equals a stated value, also at midnight on
  Sunday and across New Year (unit test).
  AC: an open, a discarded and a deleted workout and a warm-up set add nothing
  (store test).
  AC: the page fits 320 dp with 200% text (view test).
  AC: Back returns the focus to the button of History (view test).
  History shows its workouts as a list or in a calendar, with a choice at the
  top. It opens as the list. The calendar shows one month, from Monday, and
  marks each day with a workout. It opens on the month of today and goes back to
  the month of the first workout. A workout is on its local start date, as in
  the list. A tap on a marked day shows its workouts. A month opens with its
  latest marked day selected.
  AC: each mark, each month and each selected day equals a stated value, also
  across New Year, in another zone and after a delete (screen test).
  AC: the calendar fits 320 dp with 200% text (view test).
  AC: the name of each day has its date and its number of workouts (view test).
  AC: Back from the detail returns the focus to the workout (view test).
- **R12. Routines.** A routine has ordered strength and cardio activities
  with targets and optional rest overrides. A workout copies the routine.
  Changing one never changes the other.
  AC: integration tests.

### Heart rate

- **R13. Sensor.** Kynex uses the standard Heart Rate Service (0x180D,
  measurement 0x2A37) of one preferred sensor. It connects when a workout
  starts and reconnects after a loss, with the first attempt within 5 s.
- **R14. Ledger.** Kynex appends each sample to the ledger of the workout:
  bpm, contact, sensor and phone receipt time. It also appends each sensor
  event: connected, disconnected, reconnecting, stale, permission denied,
  Bluetooth off, source changed, stopped and interrupted. Entries are never
  changed. Receipt time is the phone clock, anchored to wall time at process
  start and advanced by a monotonic clock that counts sleep.
  AC: the database refuses an update of an entry. A gap always has an event
  (integration test).
- **R15. No sensor is no problem.** A missing, denied or lost sensor never
  stops logging. A value older than 5 s is shown as no value.
  AC: a workout completes with Bluetooth permission denied (device check).
- **R16. Screen off.** A foreground service keeps the open workout recording
  while the screen is off. The notification pauses and resumes. Finish
  happens in the app. While the workout is active and Kynex shows, the
  screen stays on and does not lock. A pause, a finish or a discard lets it
  turn off again.
  A timed set and a rest keep working with the screen off or locked. The
  service ticks the timers on the main thread of the app, with a partial wake
  lock while one counts. The alerts fire on time, and a set saves at its target.
  The service has the type specialUse for the timers. So a workout without a
  sensor, or without a Bluetooth permission, gets the same lock-screen timer.
  With a Bluetooth permission the service has the type connectedDevice too,
  for the sensor. It takes that type when the permission comes later.
  A pause or a resume pauses or resumes the timed set, from the notification
  or from the app. A rest that is paused gives no cue. A Stop action carries
  the run that it was made for, so a late action never stops another set.
  While a timed set or a rest counts, the notification shows the countdown
  with the system chronometer, so Kynex posts no update for each second. A
  timed set has a Stop action, and Cancel in the lead-in. It stops the set and
  saves the real time, as Stop in the app does. In the overtime the chronometer
  counts up. A rest has no new action. Stop is not offered while the workout is
  paused. Kynex updates the notification only when a timer changes its state.
  AC: a 30-minute screen-off workout on the reference device records samples
  with only explained gaps (device check). The screen stays on only while the
  workout is active (integration test).
  AC: the pulse of the process ticks a rest and a timed set without a screen.
  It gives each cue once and saves a set at its target. It also describes the
  timer and its Stop for the notification (unit tests with a manual clock).
  AC: with the screen off, a timed set of 15 s gives its cues on time and
  saves itself. Its notification shows the countdown with Stop (device check).
  AC: the same run works with the Bluetooth permission revoked (device check).
  AC: a pause from the notification freezes the timed set with no screen
  (unit test). A late Stop of an earlier set does not stop the next set (unit
  test).

### Data ownership

- **R17. Backup.** A backup file holds every completed workout with its
  heart rate ledger, the routines, the custom exercises and the settings.
  A password encrypts it (PBKDF2-SHA256, AES-GCM). Restore validates the
  whole file, shows a preview, and then merges or replaces in one step with
  a rollback copy. Backups from older versions restore.
  AC: round trip, wrong password, corrupt file, interrupted restore and
  old-backup fixtures (integration tests).
- **R18. Database snapshot.** Settings, Export database writes a consistent
  copy of the database (VACUUM INTO, integrity check) to a file that the user
  chooses. The app says that the file is not encrypted before it writes.
  AC: the snapshot opens in a plain SQLite client and answers the example
  queries (integration test, device check).
- **R19. Queryable.** The schema follows section 6. The SQL examples in
  [docs/sql](../sql/) answer the questions in their headers and are tested
  against a realistic generated history.
  AC: each example equals an independent computation (integration test).

### Updates

The updater trusts GitHub over HTTPS and the signing certificate. It has no
key of its own. The release workflow already refuses an APK without the
pinned certificate, and Android refuses an update with another signer.

- **R20. Update check.** Kynex asks GitHub for the latest release of
  `daniel-kindl/kynex`, with one unauthenticated request to
  `api.github.com`. It checks when the app launches, at most once per
  process, and when the user taps Check for updates in Settings. Kynex
  offers a release only when it is not a draft or a pre-release, and its tag
  is `vX.Y.Z`. Its version code (major * 10000 + minor * 100 + patch) must
  be higher than the installed one. It must have exactly one asset
  `kynex-X.Y.Z.apk`.
  Settings then shows Update to X.Y.Z, and the Settings tab shows a dot.
  Otherwise Settings says that Kynex is up to date. A failed check that the
  user started says that Kynex could not check. A failed launch check shows
  nothing.
  AC: the offer, each refusal and each failure (unit and integration tests).
- **R21. Download.** Kynex downloads the APK only after the user taps Update.
  The asset address must be HTTPS on `github.com`. Settings shows the
  progress and a Cancel button. Cancel also stops the verification, until
  the handoff. Kynex keeps the file only when its size
  equals the size of the asset. When GitHub gives a SHA-256 digest, the
  digest of the file must equal it. It never writes more than the size of the asset.
  AC: progress, cancel, a short file, a long file, a wrong digest and a
  wrong address (integration tests).
- **R22. Verify and install.** Kynex hands the APK to the Android installer
  only when it passes three checks. The package name equals the installed
  app. The version code equals the offered release. The APK has exactly one
  signer, the same certificate as the installed app. Otherwise Kynex deletes the file and
  says why. Android always asks the user to confirm the install. Without the
  install permission, Kynex opens the Android setting for it. Kynex never
  installs while a workout is active or paused, and checks this again just
  before Android asks.
  AC: each verification failure and the workout guard (unit tests), the
  handoff (device check).
- **R23. Network limits.** Only the updater makes network requests, and only
  to `api.github.com`, `github.com` and the asset host that GitHub redirects
  to. Kynex follows a redirect only to HTTPS on `github.com` or a host of
  `githubusercontent.com`. A request carries no account, token or identifier of the user. The
  app has the `INTERNET` and `REQUEST_INSTALL_PACKAGES` permissions for the
  updater only.
  AC: the permission and source audit (unit tests).

### Timed sets

- **R24. Timed sets.** A timed set belongs to an exercise with the form
  duration or weight and duration, such as a plank or a farmer's carry. The
  current timed set shows Start as the primary action, with the 56 dp Pause
  square beside it. A lead-in counts down first. Its length is 0, 3, 5 or
  10 s, set in Settings, Training, next to the rest default. The default is
  3 s. Cancel ends the lead-in and saves nothing.
  After the lead-in, a countdown ring runs from the target time to 0, with
  the remaining time in its center. It replaces the duration stepper, and the
  primary action becomes Stop with the name of the set. By default the set
  saves itself at the target with the target time, as Complete set does, and
  the rest starts. An exercise can count on past the target ("Count on past
  the target", in the routine editor, for the timed forms only). Its ring
  fills at the target, and the time counts up as "+0:12" until Stop. Stop
  saves the real total time. Stop before the target saves the real time. A
  run of less than one second is no set.
  Pause freezes the lead-in and the run, and Resume continues them. It is
  the same Pause square as the workout pause. The weight stays editable
  before Start and locks while the timer runs. The weight and the target time
  carry forward as in R5. The saving state and the write locks of the set log
  apply. Kynex stores a marker of the running set (workout, activity and set
  number) at Start and removes it at save, Stop, Cancel or discard. It never
  stores the ticking time (R6). If the process ends while a timed set runs, no
  set is saved. The workout then says "Set N was not saved" until the user
  dismisses it, records a set or starts another timed set. It does not come
  back after that.
  The timer belongs to the process, not to a screen. It keeps running and
  saves at the target while another screen shows, and a new workout screen
  shows the same timer. The "not saved" message follows only a real end of
  the process. The set keeps the weight and the warm-up mark that it had at
  Start, also through a pause. A pause at the target saves the set first.
  Stop and Cancel are off while the workout is paused, so the user resumes
  first. The timer measures time with the monotonic clock, so a change of the
  wall clock changes nothing. Each set that ends is saved exactly once.
  A save that fails while no workout screen shows, also while the sensor
  screen covers it, keeps its time. The next workout screen shows it as a
  draft. A pause freezes the timer before the store writes it. The runner
  is the source of truth for the saving state, so a save that ends under
  another screen leaves nothing locked. The warm-up mark is fixed from
  Start until the set is saved. A set that ends while no workout screen
  shows keeps its full outcome. The next screen applies it as an on-screen
  end does. A saved warm-up ends the mark. A failed save returns the
  weight, the time and the mark as a draft. While a timed set starts, runs or
  saves, the workout takes no new exercise and no cardio block. No done set
  can be removed then, because that would renumber the running set. A new
  workout screen shows the weight, the target and the warm-up mark that the
  running set started with.
  Alerts: the last 3, 2 and 1 s of the lead-in and of the run each give a
  short vibration and a tick. The target gives a long vibration and a tone.
  With overtime the target alert comes once and the count goes on. A rest
  gives the same ticks and end alert (R6). A timer gives each alert at most
  once per run. A late check, for example after a long sleep, skips the ticks
  that are past and still gives the end alert once. A pause gives no alert.
  The timers signal through one seam (`ITimerCues`), and a cue scheduler in
  Kynex.Core decides which cue falls due.
  The ringer mode caps the alerts. With the normal mode they give sound and
  vibration. With the vibrate mode they give vibration only. With the silent
  mode they give nothing, because Android drops the vibration of a
  notification then. The setting Timer alerts caps them further.
  AC: the lead-in is 3 s by default and 0, 3, 5 or 10 s by setting. It
  survives a restart and a backup (view-model, store and backup tests).
  AC: a lead-in of 0 gives no tick. A lead-in of 3, 5 or 10 s ticks only the
  last 3 s. The target gives one end alert, also after a late check or in the
  overtime mode (unit tests with a manual clock).
  AC: Settings, Training, Timer alerts offers Sound and vibration (the
  default), Vibration and Off. The choice is saved at once. It survives a
  restart and a backup, and it applies to the next cue (view-model, store,
  backup and view tests, with the capture Settings-training).
  AC: the alert plan follows the setting and the ringer mode: sound and
  vibration, vibration only, or nothing (unit test).
  AC: the timer passes Idle, LeadIn, Running, Overtime, Paused and Done as
  described, with the pause in the lead-in and in the run (unit test).
  AC: the set saves at the target with the target time, and a rest starts. In
  the overtime mode it saves the real total time at Stop. A Stop before the
  target saves the real time (view-model test).
  AC: Pause freezes the timer, and Resume continues it. The weight is locked
  while the timer runs and editable before Start (view-model test).
  AC: after a killed process, a new workout screen says "Set N was not
  saved". Dismissing it removes the marker (view-model and store tests).
  AC: a pause exactly at the target saves the set once. A changed weight
  survives a pause. Stop is off while paused, in the run and in the overtime
  (view-model tests).
  AC: a timer that runs while another screen shows saves at its target, and a
  new workout screen shows it. A step of the wall clock changes no time
  (view-model and unit tests).
  AC: a failed save off-screen shows as a draft on the next screen. No
  exercise is added while the timer starts, runs or saves. A new screen
  shows the weight, the target and the warm-up mark (view-model tests).
  AC: Start locks the conflicting commands until the marker is stored
  (view-model test).
  AC: the ring has the name "N seconds left" or "N seconds over", and only
  a change of state is announced (view test).
  AC: the toggle shows only for the timed forms, and the flag is stored per
  exercise and in a backup (view, store and backup tests).

## 6. Data model and semantics

SQLite is the only store. [The database guide](../database.md) documents each
table. These rules hold for every table:

- Stable text GUID identifiers. Explicit foreign keys. STRICT tables.
- Canonical units: kilograms, metres, whole seconds, bpm. The display unit
  never changes the stored value.
- Instants are UTC ISO 8601 text. A workout keeps the UTC offset at its
  start, which sets its local date.
- NULL means not recorded. Zero is a recorded zero.
- Entered and observed values are separate. Cardio average and peak heart
  rate are entered. The ledger is observed. `heart_rate_summary` is a
  derived cache. The time between two set completions is not rest.
- A built-in exercise joins through `builtin_key` to `builtin_exercise`.
  An activity keeps a snapshot of the exercise name and form.
- Schema changes are numbered, transactional migrations. Kynex makes a
  verified copy of the database before the first migration step and keeps it
  when a step fails. A migration never deletes workout data.

## 7. Persistence and recovery

- Every command is one `BEGIN IMMEDIATE` transaction with WAL and
  `synchronous = FULL`.
- The UI does not own the recording. The foreground service and the store
  do. After process death the next launch finds the open workout and offers
  Resume, Finish or Discard. Resume writes an interruption to the ledger.
- A failed store open shows a recovery screen and never resets the
  database.

## 8. UX and visual direction

- Three destinations: **Train**, **History**, **Settings**. Train starts a
  routine, a free workout or a repeat, resumes the open workout and manages
  routines and exercises. The active workout is its own focused screen.
- The active workout shows the current exercise, the set log and Complete
  set first. Complete set is at least 56 dp tall and in thumb reach. Each
  touch target is at least 48 x 48 dp. One exception: on a screen narrower than
  336 dp, a calendar day is at least 45 dp wide.
- The set log lists the done sets with a check. Then it shows the current
  set as a card with its inputs and a Warm-up toggle. The planned sets (targets)
  follow as gray rows with no check. A plan never looks like a record.
  While the store commits a set, Complete set says "Saving set N". The row
  shows only after the commit. A tap on a done set opens it in place.
  It has its inputs, Save set N, Cancel and a red Delete that asks first.
  One set is open at a time. The current set is one line, Complete set is
  off, and Android back closes the set first. After the last planned set,
  Complete set stays the primary action. A Next button, or Finish workout on
  the last activity, sits in the body.
- Dark first, one accent color, high contrast, tabular numerals for values,
  few borders and no decoration. The heart rate zones are the one
  exception: five hues from blue to red, always with the zone number. An
  action that deletes data is red. The visual tokens are in
  [DESIGN.md](../../DESIGN.md).
- The header of a strength workout shows the active time and the heart
  rate. A zone strip under it shows the live zone on the zone bar. A pause,
  a cardio activity and no sensor hide the strip. Pause is a 56 dp button
  next to Complete set. Finish and Discard are in the workout sheet, which
  opens from the title.
- A cardio activity has the same header, with the active time and the
  heart rate. Its body shows the heart rate, the elapsed time, a large zone
  bar with the zone as text, and the 5-minute trend. The
  large bar has 20 dp segments and a 32 dp current segment. Distance and
  resistance are one collapsed row until Stop. After Stop, the primary
  action is Next, or Finish workout on the last activity.
- A timed set shows its lead-in as a large number, then a 220 dp countdown ring
  with the remaining time in its center. The ring is in the action color. In
  overtime it is amber and the time reads "+0:12". Stop replaces Complete set.
  In landscape the ring is in the left pane.
- A rest shows its time and its passed share, with no heart rate. Only a
  live value has a zone (R15).
- The workout detail shows the heart rate from the start to the end of the
  workout on the zone bands. It shows the time in each zone as a bar. A
  pause has no heart rate, so it is hatched as well. A chart follows the coverage
  rules of HR-001: a gap is hatched and the line never bridges it.
- The exercise page has the choice of the metric first. Then come the latest
  and the best value as text, and the chart. Last is the best weight for each
  rep count.
  The active workout keeps its title for the workout sheet, so it does not
  open the page.
- The cardio page has the same order, without the records. A faster pace is
  higher on the chart.
- The sets per muscle have the week first, with a step back and a step
  forward. Then comes one row for each muscle: its name, a bar and its sets.
- No onboarding, no dashboard, no motivational text.

## 9. Privacy

- Kynex sends no data anywhere. Its only network requests are the update
  check and the APK download of R20 to R23.
- Logs carry no health values.
- A backup can be encrypted. A database snapshot is plain and the UI says
  so.
- Kynex never deletes workouts or heart rate entries on its own.

## 10. Technical constraints

Implementation decisions, changeable with evidence:

- C# on .NET 11, Avalonia UI with compiled AXAML bindings, SQLite through
  Microsoft.Data.Sqlite.
- Android 15 (API 35) minimum, so the Galaxy A14 5G can be the reference
  device. Phone layout only.
- Projects: Core (domain, no platform types), Infrastructure (SQLite,
  backup), App (screens), Android host.
- Distribution: signed APKs on GitHub Releases. The release workflow needs
  the owner's approval to sign and publish.
- Strict analyzers, warnings as errors, a locked restore.

## 11. Verification

- Unit tests for domain rules, integration tests on a real SQLite file for
  persistence, migrations, backup and the SQL examples.
- Migration tests start from a database at an older schema with real rows.
- Device checks on the Galaxy A14 5G: an upgrade with data, the
  journeys, a killed process mid-workout, and screen off with a sensor.
- Each report says which checks ran, on which build and device, and which
  did not run.

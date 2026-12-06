# Changelog

## Unreleased

- Set up the portable .NET project and repository checks.
- Move all projects to .NET 11 (SDK 11.0.100) and the repository checks to Node.js 26.14.0 LTS.
- Add the Android host smoke harness and device evidence. The app ID is `dev.danielkindl.kynex`.
- Write the UI in AXAML and make the analyzers strict, with Meziantou.Analyzer and Roslynator, as in Folium.
- Build and check the Android host in CI.
- Group Dependabot updates for NuGet, the .NET SDK and GitHub Actions, with a 7-day cooldown.
- Add the heart rate measurement decoder and the portable dependency check to the core.
- Add the workout session lifecycle and save working sets in a local SQLite store with versioned migrations. The Android host builds with the store.
- Run the tests on Microsoft.Testing.Platform with the `xunit.v3` package. The test command is now `dotnet test --solution Kynex.slnx`.
- Add mutation tests for the core and the store with Stryker.NET 5.2.0. Run `dotnet stryker --output artifacts/mutation`.
- Add the `Mutation tests` CI workflow. It runs only on demand and is not a required check.
- Record a set in each measurement form: weight and reps, reps, assisted reps, duration, weight and duration, and bodyweight. Kynex stores weights in kilograms and durations in whole seconds, and converts pounds exactly.
- Add the exercise catalog: 36 built-in exercises, custom exercises, archive, favorites, recent exercises and search.
- Keep a snapshot of the exercise on each activity, so that a catalog change does not change history.
- Add schema steps 2 to 5. Existing sets move to the weight and reps form. When an existing set is outside the limits of that form, the migration stops and the store keeps schema 1 and its data.
- Save activities and sets in a new order. Before, a save that swapped two stored items failed.
- Remove an activity with its sets, and move an activity to a new position, in a draft or active workout.
- Correct the values of a recorded set, and remove a recorded set, in an active workout. A corrected set keeps its identifier and its completion time.
- Add routines: create an empty routine with a name, rename it, add, remove and move its activities, and set the targets of each activity. Schema step 6 adds the routine tables.
- Start a workout from a routine. The workout gets the activities of the routine in order, with a copy of their targets. A later change to the routine or to the workout does not change the other. Schema step 7 stores the targets of a session activity.
- Save a completed workout as a new routine, with no network. The routine gets the activities in order, and the values of the recorded sets as targets. The workout does not change, and a later change to the routine does not change it.
- Repeat a completed workout. The new workout gets the activities in order, and the values of the recorded sets as targets. The completed workout does not change.
- Add cardio activities: indoor cycling, running, walking and generic cardio, with an optional distance in metres, resistance level, and average and peak heart rate in bpm. The user enters the heart rate, and no sensor is needed. An absent value stays absent. Schema step 8 adds the `session_cardio` table. A repeat copies a cardio activity with no values. Save as routine leaves cardio out.
- Start and stop a cardio activity. Kynex calculates its elapsed and active time from the stored start and stop instants and the session pauses. It writes only at the start and the stop.
- Start a rest timer after each acknowledged set, with a 90 s default. Add or take away time, skip it, or end it early with the next set. A pause freezes it, and it survives a restart. A change of the device clock while the app runs does not move it. Schema step 9 adds the `session_rest` table. Kynex does not write while the rest counts down.
- Set the rest for a routine activity, for an exercise and as the global default. A new rest uses them in this order. Schema step 10 adds the override columns and tables.
- Add the display unit: kilograms or pounds, and kilometres or miles. Kynex still stores kilograms and metres. Schema step 11 adds the `display_setting` table.
- Add the workout UI in AXAML: Home, Workouts, History, the active strength and cardio workout, the summary and the detail. It uses semantic color tokens, 48 dp targets, a 56 dp Complete set, named confirmations before a remove, finish or discard, and standard Android back.
- The Android host now shows the workout app. Its clock uses the time since boot with the sleep time (CLOCK_BOOTTIME). The smoke harness starts only in a smoke build with the intent extra `smoke`. The new `clock.boottime` check reads the clock of the process and reports when the device did not sleep, because the two clocks are then equal.
- The text follows the Android font setting, and the numeric keyboard leaves Complete set in view.
- A store that does not open, for example after a downgrade, shows a named error and what to do. History, Workouts and the display units read without the write lock.
- Record heart rate from one standard Bluetooth heart rate sensor during a workout. Kynex stores each raw value with the phone receipt time and the sensor, marks each gap, and shows a value only when it is live. The sensor screen finds, selects and forgets the preferred sensor. Schema step 12 adds the heart rate ledger.
- Keep recording a workout while the screen is off, in a foreground service. The workout notification gives Pause or Resume and Finish. Finish opens the finish question in the app. After the process ends, the next launch offers Resume, Finish and Discard, and the workout shows the missing heart rate as a gap. Schema step 13 adds the interruption entry to the heart rate ledger.
- Add the Kynex brand assets: a logo in SVG on a dark tile, an adaptive launcher icon with a monochrome layer for the themed icon, and a one-color notification icon. The recording notification uses the new icon in place of a system icon. The owner has not reviewed the assets yet.
- Show the built-in exercise names from string resources that the built-in key selects, so that a new locale can translate them. The exercise picker finds and orders exercises by the shown name. A custom exercise keeps the name of the user, and a stored workout keeps its exercise snapshot.
- Find a stable update in the public GitHub Releases, with no token. Kynex offers a release only when its signed manifest and the signed revocation ledger pass every check: Ed25519 signature, canonical JSON, pinned repository, app ID and APK certificate, no replay, not revoked, newer, and compatible. The owner can revoke a release between APK releases with a live ledger on `main`. A scheduled check runs at most once per day, with backoff and the GitHub rate limits. The update state has its own SQLite file. No production key is pinned yet, so the check sends no request. See [update metadata](docs/release/update-metadata.md).

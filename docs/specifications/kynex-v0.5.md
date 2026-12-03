# Kynex — Product & System Specification

- Related area/domain: Personal fitness / offline workout tracking / Android wearable integration
- Complexity: **Very High** (cross-platform architecture, Android lifecycle, BLE peripherals, sensitive health data, Health Connect synchronization, durable history, security-critical self-update channel)
- Specification version: **0.5**
- Status: **APPROVED (owner approval; independent review NOT RUN)**
- Author: OpenAI assistant, from owner-confirmed design decisions
- Revision date: 2026-12-03
- Approval reference: Owner explicitly approved Kynex specification v0.5 in this conversation on 2026-12-03
- Independent review: **NOT RUN — BLOCKED pending independent reviewer**
- Approved snapshot: [v0.5 full text at commit a873348b46ede1f511eb01ed93635422b5b9fa21](https://github.com/daniel-kindl/kynex/blob/a873348b46ede1f511eb01ed93635422b5b9fa21/docs/specifications/kynex-v0.5.md)
- Supersedes: draft 0.4
- Revision reason: Add owner-selected hybrid visual identity, ergonomic workout layouts, screen/state contracts, component tokens, accessibility and visual-verification acceptance criteria; retain v0.4 release/updater scope
- Source of authority: User decisions in Kynex design conversation, December 2026; DKSTACK `skills/write-spec/SKILL.md` on `main` (read December 3, 2026)

## 1. Problem statement

Existing workout tracking experiences can require accounts, online synchronization, complex planning, or separate apps for activity logging and wearable heart-rate data. The owner wants a quick, dependable Android application to record strength workouts and basic cardio, use a wearable only as a heart-rate source, and publish supported workout records to Android Health Connect. Workouts must remain usable without internet, sensors, or Health Connect. The app must preserve user-owned history and permit corrections without silently corrupting measurements or analytics.

Stakeholder: the owner, acting as the primary user. Future third-party users and additional platforms are possible but not required for initial release. There is no existing Kynex codebase or `CONTEXT.md` supplied for inspection.

## 2. Goal and intended outcome

Build **Kynex**, a local-first, phone-first Android workout logger, with a portable C# domain core and Avalonia UI. The intended observable outcomes are:

- Create, start, pause, resume, finish, edit, repeat and discard a workout without connectivity.
- Log strength exercises and basic cardio efficiently using saved routines or free-form sessions.
- Optionally acquire timestamped HR from one preferred compatible BLE sensor, including while the screen is locked, with accurate gaps and sensor provenance.
- Explore meaningful historical strength, cardio, HR-zone, and consistency statistics.
- Exchange permitted workout information with Health Connect while preserving local authority and avoiding duplicates.
- Back up and restore complete user-created records without a proprietary cloud dependency.
- Deliver minimalist dark-mode-first controls suited to training and large touch targets, using the owner-selected hybrid Kynex design direction with restrained data density and prominent workout actions.
- Publish only signed, approved stable universal APKs through public GitHub Releases and deliver opt-in, verified in-app updates without interrupting workouts or sacrificing local data.

**Success criteria (owner-approved performance policy; engineering measurements remain to be verified):** no lost acknowledged sets in controlled crash tests; no duplicate app-owned Health Connect records after repeated sync; no fabricated HR in gaps; 100% of local workout flows usable offline; device-verified recording through a 60-minute screen-off session; every documented acceptance criterion evidenced by test, screenshot, log, or review record. Cold start <=3 s, acknowledged set save <=200 ms, typical navigation <=150 ms, reconnect attempt <=5 s, and uninterrupted valid 60-minute screen-off capture under controlled conditions. Memory and battery acceptance budgets will use observed device baselines; no numeric budget was owner-approved.

## 3. Use cases

**UC-01 Quick strength:** User launches a saved routine, edits proposed set weights/reps, completes sets, receives automatic rest countdown, and finishes with a summary.

**UC-02 Spontaneous training:** User starts an empty workout and adds exercises or cardio activities mid-session; can save the result as a new routine.

**UC-03 Basic cardio:** User starts indoor cycling/running/walking without GPS, sees timer, HR and zones if a sensor is available, and optionally enters distance and resistance.

**UC-04 Hybrid sessions:** One session contains strength and cardio activities in user-defined order. Per-exercise set history and cardio values remain distinct.

**UC-05 Wearable unavailable:** User starts and finishes without HR, denies Bluetooth permission, loses connection, or switches to another saved sensor without losing the session.

**UC-06 Background session:** User locks the phone, pauses/resumes via notification, and opens the app to confirm finishing; the app manages Android service/permission constraints.

**UC-07 Historic correction:** User adds a forgotten exercise, changes a date or duration, or corrects a set. Progress metrics change, sensor timestamps do not. App-owned Health Connect records are reconciled.

**UC-08 Weekly schedule:** User assigns routines to weekdays with optional time-based local reminders, but can train at any time and skip freely.

**UC-09 Data ownership:** User exports a portable complete backup, restores it on a fresh install, and verifies all workouts, settings and HR samples survived.

**UC-10 External data:** User authorizes selected read permissions and imports other Health Connect exercise sessions as attributed, read-only entries without overwriting local-owned records.

**UC-11 Failure recovery:** After service termination, process death, backup failure, sync permission revocation, or duplicate retry, the app recovers acknowledged local progress and explains limitations.

**UC-12 Secure update:** User sees an available stable GitHub Release, reviews notes, explicitly downloads the verified APK, and confirms installation through Android after finishing any active or paused workout.

**UC-13 Interrupted/unsafe update:** Network loss, rate limits, modified APK/manifest, revoked release, low storage, installation denial, or failed first-launch database migration leaves the existing installation or recoverable user data intact.

**UC-14 Training with one hand:** User changes weight/reps and completes the current set with reachable, large touch controls while the workout remains visible and the keyboard does not obscure the primary action.

**UC-15 Accessible and degraded states:** User can complete workouts under increased Android font scaling, screen-reader use, disconnected BLE sensor, offline operation, an empty history, and updater/Health Connect errors, with recovery actions and no data loss.

## 4. Scope and boundaries

### In scope

Android handset UI, strength/cardio session engine, built-in/custom exercise catalog, free workouts and routines, schedule and optional reminders, local database, BLE HR sensor pairing/preference/connection, recorded HR and zone statistics, workout notification controls, rest timers, history editing, analytics, backup/restore, Health Connect export/import, localization-ready resources, dark-mode UI, cross-platform-compatible core abstractions, public GitHub-only APK distribution, signed/revocable update metadata, and user-controlled in-app updates.

### Out of scope

GPS/routes, mandatory watch companion, simultaneous HR aggregation, sleep/nutrition/diabetes management, cloud account/backend, social content, AI coach, automatic exercise recognition, automatic calories/VO2max/readiness estimates, calendar sync, automated workout programming, iOS/desktop app deliveries, server-side analytics, subscription billing, direct proprietary WHOOP APIs, cycling power/cadence hardware integrations, full-featured training calendar, Google Play/other official release channels, self-hosted update service, delta/patch APKs, auto-install/silent-install, automated downgrade, preview release channels.

### Owner decisions (confirmed)

| ID | Decision |
| --- | --- |
| D-001 | Product name **Kynex**. |
| D-002 | Android-first, phone-first; core designed for possible cross-platform clients. |
| D-003 | C# / latest stable .NET, preferred .NET 11; Avalonia UI preferred. |
| D-004 | Strength plus basic cardio; no GPS. |
| D-005 | Built-in and unlimited custom exercises. |
| D-006 | Hybrid saved routines + free logging and repeat previous. |
| D-007 | Optional weekday scheduling; flexible ad hoc workouts. |
| D-008 | Optional, user-timed local reminders. |
| D-009 | Single preferred wearable auto-connect with manual override. |
| D-010 | Continuous timestamped HR, zones, charts, workout comparisons. |
| D-011 | Health Connect interoperability. |
| D-012 | Adjustable automatic rest timers, per-exercise defaults. |
| D-013 | Pause/resume/finish notification controls. |
| D-014 | Manual complete export/import plus Android automatic backup where supported. |
| D-015 | Detailed training volume, exercise/muscle, HR and cardio analytics. |
| D-016 | Full historical editing, analytics recalculation, correction syncing. |
| D-017 | Minimal dark-first design; restrained colors and large controls. |
| D-018 | Local-first, no user account or mandatory backend. |
| D-019 | Q-001: .NET 11 preferred for portable code; Android host uses latest verified stable supported framework, initially .NET 10 fallback. Upgrade only after real build/device compatibility evidence. |
| D-020 | Q-002: Android 16 (API 36) minimum; ARM64 primary test target. |
| D-021 | Q-003: Manual restore supports merge and replace; merge on stable IDs, preserve divergent records for explicit conflict resolution. |
| D-022 | Q-004: Balanced performance: <=3 s cold start, <=200 ms set save, <=150 ms navigation, first BLE reconnect attempt <=5 s, 60 min screen-off test, zero acknowledged-set loss, zero duplicate HC app-owned records. |
| D-023 | Q-005: Standard BLE HRS service 0x180D / measurement 0x2A37 is the normative integration; WHOOP 5.0 and Galaxy Watch 7 tested separately, neither mandatory for v1. |
| D-024 | Q-006: Ownership-aware bidirectional HC sync: export Kynex records, import external sessions as attributed read-only, never edit external-owned data. |
| D-025 | Q-007: Retain history and raw HR until explicit deletion; optional password-encrypted manual backups. |
| D-026 | Q-008: English UI for v1; all text localization-ready, no mandatory Czech translation. |
| D-027 | U-01: Public GitHub repository and GitHub Releases are the sole official release/distribution channel; no authentication for downloads. |
| D-028 | U-02: Stable SemVer releases only; exclude drafts/pre-releases. |
| D-029 | U-03: Automatic launch/periodic update checks; explicit consent before downloading and installing. |
| D-030 | U-04: Verified release pipeline with pinned APK signing certificate, SHA-256 integrity verification and protected signing credentials. |
| D-031 | U-05: Recovery-first upgrade, migration backup and transactional migrations; no automatic APK downgrade. |
| D-032 | U-06: Each stable release publishes exactly one signed universal installable APK. |
| D-033 | U-07: In-app update banner and optional notification; updates remain optional and dismissible indefinitely. |
| D-034 | U-08: User-initiated background download with progress, retry and resumability where supported. |
| D-035 | U-09: GitHub Actions performs builds/tests automatically; release signing and publishing require explicit owner approval. |
| D-036 | U-10: Permanent APK signing key with secure, encrypted offline recovery backup; no planned rotation. |
| D-037 | U-11: Strict SemVer tags and monotonically increasing Android `versionCode`. |
| D-038 | U-12: Downloads may continue during active workouts; installation is deferred until workout is finished/discarded. |
| D-039 | U-13: Direct update to latest stable release from any supported older installed release, with verified database migrations. |
| D-040 | U-14: Independently cryptographically signed update manifest verified with embedded public key; includes APK hash, version, package ID and compatibility. |
| D-041 | U-15: Signed release revocation list; refuse revoked versions, including cached downloads. |
| D-042 | U-16: Exponential backoff, GitHub rate-limit awareness, cached metadata, offline operation and manual retry. |
| D-043 | U-17: Check free storage; retain at most one verified pending APK; clean obsolete artifacts; temporarily retain resumable partial downloads. |
| D-044 | Owner-selected hybrid visual direction: restrained data density combined with larger, ergonomic workout controls; minimal dark-mode-first appearance. |
| D-045 | Owner selected the refined Kynex UI mockup direction for further design. Mockup layouts express visual intent, not literal authoritative sample data, unapproved features, fixed logo geometry or pixel-perfect implementation. |

### Constraints

- **C-001:** UI must not own the active workout recording lifetime; Android service controls hardware recording and storage.
- **C-002:** Portable core cannot depend on `Android.*`, Avalonia, or Health Connect types.
- **C-003:** Local workout database is authoritative for Kynex-created data; imported third-party records remain attributed and read-only.
- **C-004:** No health data sent to third-party servers or included in routine diagnostic logs.
- **C-005:** Only latest compatible stable SDKs/libraries at implementation, with lock/pin and dependency compatibility evidence. No preview/beta/RC/nightly.
- **C-006:** .NET 11 is preferred for portable code, but the Android host must use a **verified** stable Avalonia/.NET Android combination. Start with `net10.0-android` as documented fallback; attempt `net11.0-android` only behind a compatibility gate. Any shared assembly consumed by the Android host must provide a compatible target (e.g. `net10.0` multitarget). Do not reference a net11-only assembly from a net10 host.
- **C-007:** Android 16 (API 36) is the minimum OS. Standard BLE Heart Rate Service (UUID 0x180D, measurement 0x2A37) is the supported interoperability contract. Do not promise WHOOP 5.0 or Galaxy Watch 7 direct compatibility without device tests; a watch bridge is out of v1 scope.
- **C-008:** System auto-backup is best-effort, potentially quota limited; manual backup is full-fidelity path.
- **C-009:** Android target permissions, foreground-service policies, notification behavior, and Health Connect availability must be checked against Android 16 / selected target SDK before release.
- **C-010:** English resources only at launch, but every UI and notification string must be externalized for later translation.
- **C-011:** Do not auto-delete local workouts or HR samples. Full manual backup encryption is optional and user-password-based; no weak or proprietary cryptography.
- **C-012:** Only public GitHub Releases in the pinned canonical repository are official distribution. No GitHub token, custom update server, Play Store channel or proprietary analytics is required.
- **C-013:** The release publisher and updater shall authenticate the signed manifest and signed revocation ledger with a pinned offline-trusted verification key; the APK shall have a separate consistently pinned Android signing certificate. SHA-256 alone is not an authenticity mechanism.
- **C-014:** Android's package installer and user authorization remain authoritative. Do not silently install, request unnecessary elevated privileges, downgrade automatically, or install while any session is active/paused.
- **C-015:** Publishing production signing material, production release credentials, manifest-signing secrets or protected workflow permissions to untrusted pull request runs is prohibited. A stable release requires explicit owner approval.
- **C-016:** Update checks and downloads shall not transmit workout/HR history; use network calls only to the GitHub release endpoints and redirects required to fetch the public artifacts, with TLS and no embedded secret.
- **C-017:** Any migration blocking startup must preserve a complete recoverable pre-migration user-data snapshot before schema changes. An update failure must not silently revert or delete historical health data.
- **C-018:** Kynex UI must use semantic design tokens instead of repeated raw colors; the brand uses one blue accent with restrained neutral surfaces. Status colors have explicit meanings and must never alone communicate a state.
- **C-019:** Native Android touch targets must be at least 48 x 48 dp; primary training buttons target 56–64 dp height, with layout adaptable to Android font and display scaling. Do not rely on image mockup pixel dimensions.
- **C-020:** The initial design is dark-first, not a promise of a light theme in v1. Follow system accessibility preferences, support increased font sizes, reduced motion and semantic accessibility labels/announcements.
- **C-021:** Refined mockups are visual reference artifacts, not test evidence; absent implemented screens, DKSTACK visual verification is NOT RUN. Do not infer nutrition/sleep/health dashboards, estimated 1RM, calorie estimation or other out-of-scope capabilities from illustrative mockup text.

### Assumptions (environmental; not owner decisions)

- **A-001:** An Android 16 physical ARM64 device and a conforming reference BLE HRS sensor will be available for release validation. Without them, the device tests are BLOCKED.
- **A-002:** An accessible Health Connect installation and test records can be prepared without production user health data. Without these, Health Connect validation is BLOCKED.
- **A-003:** Exact stable .NET/Avalonia/AndroidX combinations can be selected at implementation time; if none supports required behavior, the specification must be revised rather than silently relaxed.

### Proposed engineering defaults retained from v0.3 (not separately owner-approved)

These are reversible implementation policy proposals that resolve specification ambiguity, not new feature decisions. They become authoritative only if the owner approves this exact revised specification:

- **P-001 (units):** Default weight kg, distance km and 24-hour time; user can choose supported display units. Store measurements in canonical typed units and convert only at input/output. Locale controls formatting independently of units.
- **P-002 (HR zones):** Default five contiguous zones at 50/60/70/80/90/100% of a user-configured maximum HR. Initial max-HR estimate uses `220 - age` **only if age is provided**; clearly label this as a rough estimate, not a medical threshold. Without age or a supplied maximum, zone summaries show `Not configured` while raw BPM still records. On any settings change, preserve the per-session zone configuration snapshot and avoid silently rewriting historical zone results.
- **P-003 (rest precedence):** Routine-activity override > exercise override > global default; per-session +/- adjustments affect only the current timer. Defaults: global 90 s, warm-up 45 s. Pause freezes countdown; resuming restores remaining time. Manual skip/next-set ends the timer.
- **P-004 (single active session):** Exactly one active/paused workout at a time; subsequent start opens existing session or requires explicit finishing/discarding.
- **P-005 (catalog/cardio):** Initial shipped catalog is curated for common movements; no fixed count is a release gate. Cardio types ship with indoor cycling, running, walking and generic cardio.
- **P-006 (reminders):** Disabled by default, scheduled locally and user-toggleable.

### Resolved specification questions

| ID | Owner-confirmed resolution | Remaining evidence / release gate |
| --- | --- | --- |
| Q-001 | .NET 11 preferred portable core; stable verified .NET 10 Android fallback permitted. | **TECHNICAL GATE:** Build and run exact Avalonia/.NET/Health Connect combination on Android 16. The framework strategy is settled; compatibility is not yet demonstrated. |
| Q-002 | Android 16 (API 36) minimum; ARM64 primary. | Device instrumentation evidence. |
| Q-003 | Merge and replace backup restores; merge by stable IDs and retain conflicts for user resolution. | Integration tests of divergent branches and atomicity. |
| Q-004 | Balanced performance thresholds, including 3 s/200 ms/150 ms/5 s and 60 min recording. | Benchmark on physical Android 16 hardware; battery/memory baseline to be captured. |
| Q-005 | Standard BLE HRS normative; WHOOP 5.0 and Galaxy Watch 7 separate optional compatibility verifications. | Reference HRS sensor device test; named devices reported supported/unsupported/untested individually. |
| Q-006 | Ownership-aware HC export and read-only external import. | Health Connect API instrumentation and permission tests. |
| Q-007 | Unlimited local retention; optional password-encrypted full exports. | Round-trip, confidentiality and archive-safety tests. |
| Q-008 | English initially; localization-ready resources. | Resource and formatting audit. |

**Open owner questions:** none for the eight recorded issues; proposed engineering defaults in this draft require owner approval of the full v0.4 revision. **Unverified technical gates:** Android runtime/binding compatibility, real-device BLE/background capture, Health Connect interoperability, signed GitHub release distribution, Android 16 download/install behavior, and measured performance. These are release verification tasks, not new owner-policy questions. The draft must not be called independently reviewed or approved.

## 5. Requirements and constraints

**Evidence conventions:** `UT` deterministic unit test; `IT` local integration test; `DT` physical Android/device test; `UI` screenshot/interaction test; `HC` Health Connect instrumentation; `SEC` security/privacy audit; `MAN` documented manual acceptance. Each `R` maps to its matching `AC`; completion evidence must record device/API/package versions and test results.

### Session and exercise requirements

| Requirement | Observable behavior | Acceptance criterion and evidence |
| --- | --- | --- |
| R-001 | Create and start strength, cardio, or mixed session offline. | AC-001: Start each type in airplane mode, save, reopen with expected activities (`DT`, `IT`). |
| R-002 | Track explicit session state: draft, active, paused, completed or discarded. | AC-002: Invalid transitions rejected; paused time excluded from active duration (`UT`). |
| R-003 | Keep at most one active session; acknowledged edits are durable. | AC-003: Simulated restart preserves all previously acknowledged sets; duplicate start does not create second active session (`IT`, `DT`). |
| R-004 | Track weight+reps, reps, assisted reps, duration, weight+duration and bodyweight loading forms. | AC-004: Each schema accepts valid input and rejects invalid weights/reps/duration; historic values display correctly (`UT`, `UI`). |
| R-005 | Provide built-in catalog, favorites/recent/search and custom exercises. | AC-005: Custom item survives restart/export; built-in modification never corrupts recorded workout (`IT`, `UI`). |
| R-006 | Start saved routine, free workout, or repeat previous. | AC-006: Run all three; changing a session leaves original routine untouched (`IT`). |
| R-007 | Edit activities and sets during active session. | AC-007: Added, removed, reordered, completed and corrected items persist without losing HR data (`IT`, `UI`). |
| R-008 | Calculate completed working-set PRs and basic volume. | AC-008: Warmups excluded, ties and deleted record handled deterministically; bodyweight not given invented external load (`UT`). |
| R-009 | Automatic rest countdown uses exercise/routine/global defaults, +/- adjustments, skip, early next set. | AC-009: Timer remains correct after lock/pause/resume and process restoration, with no background one-second writes (`UT`, `DT`). |
| R-010 | Basic cardio records elapsed/active time, manual distance and resistance, optional HR. | AC-010: Cardio is fully completable without location/BLE permissions; absent fields remain absent (`DT`, `IT`). |
| R-011 | Completed workouts show summary and support full correction. | AC-011: Editing date, time, notes, exercises, sets or cardio values changes only intended records and recalculates associated metrics (`IT`). |
| R-012 | Source measurements remain unchanged by metadata edits. | AC-012: A corrected workout time alters analytic inclusion window, not raw HR timestamp/BPM/source (`UT`, `IT`). |
| R-013 | Delete/discard is explicit and recoverable where supported. | AC-013: Confirm destructive action; canceled action changes nothing; deletion triggers correct local and sync tombstone state (`UI`, `IT`). |

### BLE/recording and Android lifecycle requirements

| Requirement | Observable behavior | Acceptance criterion and evidence |
| --- | --- | --- |
| R-014 | Discover/save standard Bluetooth LE Heart Rate Service peripherals. | AC-014: On Android 16, connect a conforming HRS 0x180D device, subscribe to 0x2A37 notifications, capture correct BPM and reconnect with known identity, respecting permissions (`DT`). |
| R-015 | Auto-connect preferred sensor at start; manual sensor override. | AC-015: Preferred device selected after restart; user override is used for active session; only one source active. Test WHOOP 5.0 and Galaxy Watch 7 independently and publish observed compatibility rather than implying guaranteed support (`DT`). |
| R-016 | Store HR measurements with timestamp, BPM, session, source and recording/connection state. | AC-016: Controlled signal and loss scenario yields ordered samples, explicit gap and correct source (`DT`, `IT`). |
| R-017 | Disconnect, stale sample, absence and permission denial cannot interrupt workout. | AC-017: Continue logging across all conditions; do not display old BPM as live or interpolate gap (`DT`, `UI`). |
| R-018 | Recording operates screen-off via Android foreground service where OS permits. | AC-018: Run a 60-minute screen-locked workout with a controlled 1 Hz reference HRS sender on Android 16, verified independently at transmitter and recorder. App-side missing samples during healthy transport must be zero over the run; documented transmitter/OS interruptions are reported separately and never fabricated. Check timestamps, service states, screen state and gap ledger (`DT`). |
| R-019 | Active notification supports pause/resume and finish. | AC-019: Pause/resume work without UI; finish requires user confirmation in UI, no accidental loss (`DT`, `UI`). |
| R-020 | Recover persisted unfinished workout after process death or restart. | AC-020: Resume/finish/discard shown on next launch; recorded samples remain; missing interval shown as gap (`DT`, `IT`). |
| R-021 | HR zones editable; zone coverage accurate. | AC-021: Apply algorithm HR-001 below to irregular samples, boundaries, pauses and gaps; compare exact expected zone seconds, time-weighted average and coverage to fixture set HR-F01..HR-F06 (`UT`). |

### Scheduling, analytics and presentation requirements

| Requirement | Observable behavior | Acceptance criterion and evidence |
| --- | --- | --- |
| R-022 | Weekday routine assignment independent of workout records. | AC-022: Moving/skipping scheduled occurrence does not change saved routine or past session (`IT`, `UI`). |
| R-023 | Local reminders have user-selected weekday times and are optional. | AC-023: Disabled by default; no alert for completed planned occurrence/active workout; reschedule after reboot and clock change where platform permits (`DT`). |
| R-024 | Show activity/history calendar and session details. | AC-024: Multiple sessions/day, cross-midnight activity and timezone changes present consistent dates (`UT`, `UI`). |
| R-025 | Detailed strength analytics: working sets, volume, PRs, exercise and muscle trends. | AC-025: Results match independently computed reference fixtures before/after corrections (`UT`, `IT`). |
| R-026 | Cardio analytics: duration, time series, HR average/peak, zones and matched activity comparisons. | AC-026: Missing samples lower coverage rather than introducing zero BPM; calculate average and peak by HR-001, and return `Unavailable` when covered time is zero (`UT`). |
| R-027 | Minimal dark-first UI, comfortable controls, accessible labels and scaling. | AC-027: Critical actions remain usable at large fonts; touch controls >=48dp equivalent on Android; contrast/accessibility inspected (`UI`, `MAN`). |
| R-028 | No mandatory sensor, Health Connect, account, internet or GPS for basic logging. | AC-028: Full strength and basic cardio workflow succeeds offline with permissions denied (`DT`). |

### Persistence, Health Connect, privacy and cross-platform requirements

| Requirement | Observable behavior | Acceptance criterion and evidence |
| --- | --- | --- |
| R-029 | SQLite local authority, transactional writes and versioned migrations. | AC-029: Repeat and failed migration tests maintain recoverable old state; set edits atomically persisted (`IT`). |
| R-030 | Export app-owned completed sessions and valid HR data to Health Connect with stable record IDs/versions. | AC-030: Export then read back app-owned exercise and associated HR records; repeated writes create no duplicate app-owned records; revocation blocks sync but not local logging (`HC`). |
| R-031 | Correct/delete only app-owned exported records, reconcile associated HR entries. | AC-031: Corrected boundaries and deletions remove/update Kynex-owned records without touching unrelated data (`HC`). |
| R-032 | Import selected third-party Health Connect sessions as attributed read-only history. | AC-032: Apply HC-001 reconciliation: import/upsert same external source identity, refresh changed records, remove stale imported copies only on confirmed source deletion, and distinguish permission loss from deletion. Repeated import and change/delete tests produce no duplicates; never mutate third-party HC records (`HC`, `IT`). |
| R-033 | Sync runs asynchronously, persisted retry/outbox, with informative non-blocking status. | AC-033: Revoke permission/offline/kill process and retry; local result durable; successful retry resolves queue once (`IT`, `HC`). |
| R-034 | Manual full-fidelity, versioned export/import with validation and replace/merge preview. | AC-034: Apply BK-001 restore contract: preview additions/identical/conflicts/deletions, resolve each divergent same-ID conflict before commit, preserve relationships and explicit tombstones, stage then atomically commit or restore pre-import state. Validate corrupt/wrong-password/oversize archives without changing user data. Verify complete HR/routine/exercise round-trip (`IT`, `SEC`). |
| R-035 | Enable supported Android system backup as supplementary path with explicit eligible-data rules. | AC-035: On supported test setup restore eligible data; UI describes quota/availability limits and fallback (`DT`, `MAN`). |
| R-036 | Store no sensitive readings in normal logs, keep privacy-first and offline. | AC-036: Audit release logs, crash reports, storage paths, permissions and network calls; no unexpected data egress; raw HR and session data remain until explicit user deletion (`SEC`, `IT`). |
| R-037 | Cross-platform domain core uses no Android/Avalonia/Health Connect types. | AC-037: Core builds/tests without Android SDK; dependency check finds no platform assemblies; build a compatible core target referenced by the chosen Android host and test preferred .NET 11 path separately (`IT`, `DT`). |
| R-038 | All third-party dependencies pinned, stable, and legal for distribution. | AC-038: Reproducible restore/build, dependency report/licensing and security audit recorded (`IT`, `SEC`). |
| R-039 | Meet balanced latency and BLE retry budgets on Android 16 reference device. | AC-039: Execute PERF-001 workload on a documented Android 16 ARM64 device; for each timed operation require p95 <=3 s cold launch, <=200 ms acknowledged set save, <=150 ms navigation and <=5 s first reconnect attempt over defined trial counts. Report all samples, failures and instrumentation (`DT`). |
| R-040 | Externalize all visible strings and format values with locale-aware infrastructure. | AC-040: UI/notification string audit finds no embedded English literals requiring translation; initial locale English; future locale resources can be added without editing domain logic (`UI`, `IT`). |
| R-041 | Permit unlimited local retention while keeping export optionally password-encrypted. | AC-041: No automatic HR/workout pruning; password-protected backup cannot be read with wrong password and round-trips with correct password; unencrypted manual export remains explicit user choice (`IT`, `SEC`). |

### UI/UX and visual identity requirements

All UI acceptance is tested on native Android 16 using Avalonia UI, not inferred from concept images. The selected style is a *hybrid* of restrained, information-dense sections and prominent ergonomic training controls. All dimensions below are Android density-independent dp unless specified.

| Requirement | Observable behavior | Acceptance criterion and evidence |
| --- | --- | --- |
| R-055 | Apply a single coherent dark-first Kynex visual system. | AC-055: Home, Workouts, active Strength, active Cardio, History, Progress, Settings and updater surfaces use the same semantic background/surface/text/action/status tokens. Audit styles for hardcoded colors outside token definitions; verify reference screenshots (`UI`, `REV`). |
| R-056 | Prioritize ergonomics while recording sets. | AC-056: The primary Complete Set action remains discoverable/reachable with one hand and is at least 56 dp tall; weight/reps adjusters and all touch controls are at least 48 x 48 dp; the numeric keyboard does not hide save/complete actions (`UI`, `DT`). |
| R-057 | Maintain a clear workout-specific hierarchy. | AC-057: Strength presents current exercise, set inputs/history and completion before secondary metrics; cardio presents elapsed time, live HR and zone ahead of graphs; no fake HR/energy/distance values when unknown (`UI`, `DT`). |
| R-058 | Deliver navigable core screen flows with predictable controls. | AC-058: Home -> routine/free workout -> active -> finish summary -> History -> detail/edit works through standard Android back navigation; bottom navigation is consistent on non-recording top-level screens; active workout has an accessible route back without losing state (`UI`, `DT`). |
| R-059 | Express status and errors without relying on color. | AC-059: Completed sets, active/paused state, disconnected sensors, empty history, offline, HC sync pending/failure and updater failure each show descriptive text and icon/state, with recoverable actions; no control is represented as an inert decoration (`UI`, `A11Y`). |
| R-060 | Support Android accessibility and text scaling. | AC-060: Test narrowest supported Android 16 phone width, portrait and landscape, largest OS font setting, TalkBack and keyboard focus; no clipped critical content; accessible names/roles, reading order and status announcements validated; textual contrast >=4.5:1 (large >=3:1), non-text state/focus >=3:1 (`A11Y`, `UI`). |
| R-061 | Follow a unified icon, typography and spacing system. | AC-061: One outline icon family with 24 dp base grid and consistent stroke, icon-only actions named for accessibility, 4 dp spacing scale, visually distinct headings/body/metrics and tabular numeric display; no emoji icons (`UI`, `A11Y`). |
| R-062 | Show meaningful loading and empty states without layout jumps. | AC-062: Known-layout asynchronous regions use skeleton placeholders; instant local operations remain immediate; longer operations show non-blocking feedback, empty states provide next action, failures preserve entered data and describe recovery (`UI`, `DT`). |
| R-063 | Keep active session actions safe and explicit. | AC-063: Pause/resume, complete set and finish have distinct labels/states; destructive/discard actions require named confirmation; finished workout summary is navigable and does not lose focus or state on returning to Home (`UI`, `DT`). |
| R-064 | Keep graphs readable without creating dashboard clutter. | AC-064: Strength and cardio progress use labeled axes/units, selected series, time-period filters, missing-data cues and concise visible summaries; at narrow width charts remain readable or offer an accessible data alternative (`UI`, `A11Y`). |
| R-065 | Treat brand assets as a coherent source-controlled design system. | AC-065: Final logo/launcher icon and monochrome notification icon are separately reviewed vector/source assets; adaptive icon foreground/background and small-size legibility are inspected; mockup-only provisional icon is not auto-adopted (`UI`, `REV`). |
| R-066 | Provide visual-verification evidence for every changed screen/state. | AC-066: Capture actual Avalonia Android 16 renders at narrowest supported width and a wider target, supported theme, empty/loading/error/focus/disabled/connected/disconnected states as applicable; check TalkBack, largest fonts, target sizes, contrast, keyboard focus and reduced motion. Report PASS/FAIL/NOT RUN and trace screenshots to each screen (`UI`, `A11Y`, `REV`). |

### GitHub distribution and in-app update requirements

| Requirement | Observable behavior | Acceptance criterion and evidence |
| --- | --- | --- |
| R-042 | Only public, stable GitHub Releases in the canonical repository are eligible for in-app updates. | AC-042: Draft, pre-release, foreign repository, unsigned/malformed metadata and missing universal APK are ignored; public access succeeds with no credentials (`IT`, `SEC`). |
| R-043 | Determine upgrade eligibility using strict SemVer, increasing Android `versionCode`, package ID, min SDK and supported ABI. | AC-043: Reject equal/older SemVer, non-increasing code, wrong application ID, incompatible SDK/ABI and inconsistent release/APK metadata; direct latest-stable upgrades succeed (`UT`, `IT`, `DT`). |
| R-044 | Automatically check periodically/at launch with cooldown; provide manual check and cached offline status. | AC-044: At most one scheduled check per 24 h under normal operation, manual bypass, conditional requests where supported; rate limits, offline and failures do not block workout use (`UT`, `IT`). |
| R-045 | Clearly notify about optional updates without forcing download or install. | AC-045: Dismissible in-app banner, optional system notification, readable release notes; dismissing does not suspend workout use; automatic checks never initiate downloads (`UI`, `DT`). |
| R-046 | Download a chosen APK in a user-initiated background operation with resumability, progress, bounded retry and storage control. | AC-046: Test process backgrounding, pause/network loss, valid HTTP range resume, unsupported range restart, low disk, 429/5xx and cancellation; at most one verified pending APK persists (`DT`, `IT`). |
| R-047 | Cryptographically authenticate release metadata, APK hash, signer, and revocation before offering installation. | AC-047: Tampered/replayed manifests, wrong key/signature/hash, foreign APK certificate, revoked release and stale revocation state are rejected before installer invocation (`SEC`, `IT`). |
| R-048 | Installation always requires explicit user action and Android's installer authorization. | AC-048: `REQUEST_INSTALL_PACKAGES` / unknown-source permission denial is handled with platform guidance; no silent install; user cancel leaves app/data intact (`DT`, `UI`). |
| R-049 | Never invoke installation while an active or paused workout exists. | AC-049: Download may complete during active/paused sessions, but install action remains unavailable; after completed/discarded state and fresh verification, user can install (`IT`, `DT`). |
| R-050 | Preserve user data through direct updates and schema migrations. | AC-050: Before new-version migration create verified recovery snapshot; update directly from each supported historical release fixture; interrupted/failed migration preserves recoverable pre-migration data (`IT`, `DT`). |
| R-051 | Publish signed release assets through an approval-gated GitHub Actions pipeline. | AC-051: PR/tag builds cannot access production keys or publish stable release; owner-approved protected environment signs and publishes exactly one universal APK plus manifest, manifest signature, signed revocations and notes; checks required (`SEC`, `IT`, `MAN`). |
| R-052 | Pin one long-lived production APK signing identity and maintain offline recovery backup. | AC-052: Releases share identical signing certificate fingerprint; protected secrets are absent from logs/artifacts; encrypted offline recovery procedure is documented and independently verified (`SEC`, `MAN`). |
| R-053 | Handle bad releases with signed revocation and refuse revoked cached or newly fetched artifacts. | AC-053: Revocation of installed-candidate version blocks fresh download and previously verified pending APK; current installed release is warned but never auto-uninstalled; a newer safe release remains selectable (`SEC`, `IT`). |
| R-054 | Maintain release metadata, download/verification state and cleanup policies without storing user health data in update diagnostics. | AC-054: Confirm resumable partials expire by configured TTL, failed/obsolete downloads are removed, one verified APK retained, no health-data fields appear in HTTP headers/logs; bad downloads cannot exhaust storage (`IT`, `SEC`). |

### Deterministic interoperability and measurement contracts

**HC-001 — ownership-aware incremental Health Connect reconciliation**

1. Identity for each imported external record is `(Health Connect source package/origin, record type, record ID)`; never deduplicate solely by timestamps, name, or duration. Store original IDs and last-seen source revision/change token where available. Imported records remain read-only projections, not Kynex-owned workouts.
2. Initial import is permission-scoped; incremental refresh processes additions, updates and deletions when the API supports change tracking. If a change token expires, run an authorized full reconciliation over the supported read window, and display partial-history limitations rather than assuming completeness.
3. An updated external record replaces its cached projection transactionally; a confirmed source deletion removes the cached projection (or leaves a non-health-data tombstone for sync history). Permission denial, inaccessible history, transient read failure and absent pagination results **never** count as proof of deletion.
4. Identify Kynex's own exported records by ownership mapping and exclude them from third-party imports. Never write an external record ID via Kynex's writer. Export changes/deletions only through Kynex-owned mapping, with stable IDs and monotonic version. Associated Kynex HR records have independently tracked IDs, so correcting or deleting the session reconciles those records too.
5. External edits can appear as refreshed read-only history but cannot be edited or deleted by Kynex at the source. Kynex must explain origin and stale-cache state on permission loss. Tests cover two external sources with identical timestamps, external update, confirmed deletion, permission revocation, expired token and process interruption.

**BK-001 — restore merge/replace semantics and transactional safety**

1. Preview validated backup manifest/schema, record counts, dependencies, and actions before any mutation. Matching stable IDs with equal canonical content are skipped. Missing IDs are imported. Different content for the same ID is an explicit conflict; never auto-use last-write-wins.
2. Each conflict must offer **Keep local**, **Use backup**, or **Keep both as a separate copy**. Keep both creates new stable IDs for the conflicting aggregate and recursively remaps owned descendants/foreign keys; never alias one sample/set to two unrelated sessions. Unresolved conflicts block commit. The user can cancel with no changes.
3. Replace mode shows destructive consequences and requires confirmation; it restores the archive as a complete authoritative local snapshot, including deletions/tombstones, but excludes nonportable system permission grants, BLE runtime credentials and device-specific secrets. Replace does not grant Health Connect permissions and must schedule ownership-safe reconciliation rather than silently deleting third-party records.
4. Merge does **not** infer deletion from a record missing in the archive. An explicit tombstone for a Kynex-owned ID is a conflict if local state diverged; user resolves it. Imported Health Connect projections never acquire Kynex ownership through restore. Duplicate IDs within an archive are invalid.
5. Restore into a validated staging database/file; enforce archive path, count, size, compression-ratio and schema limits, referential integrity and checksums; swap/copy transactionally with a pre-restore rollback snapshot and durable completion marker. On power loss, next launch exposes one complete state (old or fully restored), not a partial merge. Test interrupt before/after commit and archive with broken foreign keys.
6. Password encryption must use a widely reviewed authenticated encryption scheme plus a password KDF with per-backup random salt and documented parameters; verify authenticity before any restore. Plaintext export requires explicit acknowledgment of sensitivity.

**HR-001 — timestamped HR series interpretation**

1. Persist raw BPM, original observation timestamp (phone receipt monotonic + mapped UTC), sensor ID, state, and sample order. Android HRS notifications do not necessarily include sensor-supplied timestamps; mark timestamps as phone reception times rather than claiming source-side capture time. Deduplicate identical retransmissions only when a reliable event identity exists; otherwise preserve observed events and use stable ordering.
2. Use right-continuous, piecewise-constant HR: sample at `t[i]` represents `[t[i], min(t[i+1], t[i]+5s, active-end))` only while the same sensor is connected, HR recording is active and the workout interval is unpaused. Require strictly positive intervals; repeated timestamps contribute zero duration, and samples outside active session intervals contribute zero active coverage.
3. Never bridge a disconnect, permission loss, recording outage, sensor switch or paused interval. Split at every event boundary. On paused intervals, samples may be retained but are excluded from active duration, active zones and active average by default.
4. Coverage denominator = total eligible unpaused session duration; numerator = union of valid observed intervals. No sample extends past `5s` without another valid sample. The remaining time is missing coverage. Store coverage as seconds and percent; show `Unavailable` for zero coverage.
5. Time-weighted mean = `sum(BPM * valid_seconds)/sum(valid_seconds)` (round to nearest whole bpm for display); peak = largest valid sample BPM within covered eligible intervals; each zone duration = union of intervals whose BPM falls in its configured half-open boundary, with uppermost zone inclusive at its top limit. Values outside zone boundaries count toward valid HR coverage but not zone time and display separately as out-of-range.
6. Freeze each session's zone thresholds/configuration snapshot when started. Later preference changes affect future sessions only; an explicit `Recalculate using current zones` creates a derived-view revision without changing observations. The estimated max-HR formula is not a physiological guarantee.
7. Reference fixtures: **HR-F01** constant 120 bpm at 1 Hz for 10s => coverage 10s when an explicit next sample/valid endpoint is present; **HR-F02** samples at 0s and 10s with no intermediate => first covers 5s, not 10s; **HR-F03** disconnect at 3s => coverage at most 3s for prior observation; **HR-F04** pause from 4s to 7s => zero active coverage in pause; **HR-F05** two samples sharing timestamp => zero double-counting; **HR-F06** no samples => zero coverage, average/peak/zones unavailable. Fixture outputs must be independently asserted.

**REC-001 — background recording acceptance and failure attribution**

1. Record a 60-minute Android 16 screen-off test with a separately logged 1 Hz HRS test transmitter, stable test location, Bluetooth permissions enabled, system battery state captured and active foreground-service notification. The recorder logs receive count and monotonic timestamps, connectivity events, process/service starts/stops, and permission changes without personal health data in diagnostic output.
2. **App-side unexplained interruption:** the transmitter's transport and Android Bluetooth callbacks remain healthy but the app fails to persist an expected notification, foreground service stops unexpectedly, or an unexplained >5s gap appears. Such events fail AC-018. An independently evidenced sensor/transport or OS-enforced outage is classified separately and reduces coverage but does not permit the app to fill gaps or claim 100% capture.
3. Exercise pause/finish and intentional disconnect are expected boundaries, not interruptions. Log all classification evidence; if attribution cannot be determined, classify as unexplained and fail the run. Repeat with process termination to verify recovery and no fabricated recording across downtime.

**PERF-001 — reproducible Android 16 benchmark**

1. Record device model, SoC, RAM, Android build, app configuration, runtime/Avalonia versions, power mode and thermal state; use release non-debug build, airplane mode except required Bluetooth, warmed device, and a consistent 1,000-session dataset with >=20,000 sets and >=250,000 HR samples. Seed data deterministically.
2. Cold start: force-stop and launch to fully interactive home, 30 trials. Set-save: change and durably commit a working set, 100 trials, inclusive of DB commit acknowledgment. Navigation: home/history/progress/routine/detail screen transitions across the seeded dataset, 20 trials per transition (>=100 total). BLE reconnect attempt: scripted peripheral disconnect, 30 trials, start measured from app's detected disconnect to issued connection attempt (not reconnection success).
3. Require operation-level p95 under the corresponding D-022 limit; include failed and timed-out trials as failures, not discarded observations. Collect full raw durations, median/p95, instrumentation timestamps and a written repeat procedure. UI times start at interaction and end when content is responsive, not at animation start. Cold-start times are wall-clock, measured using device instrumentation.
4. If a reference device becomes unavailable, tests are **NOT RUN / release blocked**, not silently relaxed. Battery and memory baselines are recorded without invented pass numbers; abnormalities trigger investigation and an explicit documented decision before release.

**UPD-001 — secure GitHub update and release contract**

1. **Discovery and versioning:** Query the fixed canonical public GitHub repository over HTTPS. Enumerate published non-draft, non-prerelease releases, select the highest eligible valid SemVer stable version (do not assume response order), and require its Android `versionCode` to exceed the installed version. A missing, incomplete, untrusted or revoked release is ineligible. Cache last successful signed state and ETag/conditional HTTP metadata where supported; scheduled checks no more frequently than 24h by default, but allow a manual check any time. GitHub API or network unavailability must not block workouts.
2. **Artifact contract:** One signed, universal `.apk` per stable release, with release notes, canonical signed manifest, signature and current signed revocation ledger. Manifest includes schema version, repository/release identity, SemVer, Android versionCode, immutable APK asset identity/path, size, SHA-256, application ID, min Android SDK (>=36), applicable ABI set, APK signing-certificate SHA-256 fingerprint, and monotonic metadata sequence. The APK's on-disk manifest and actual signing cert must match expected values. All URLs are restricted to official GitHub endpoints and their validated TLS redirect destinations; no tokens in the client.
3. **Manifest authentication:** Verify detached Ed25519 signature over canonical manifest bytes with a compile-time pinned update-metadata public key; reject ambiguous JSON, noncanonical encodings, unknown mandatory schema versions, conflicting release metadata, oversized metadata, expired/invalid signatures where explicit validity fields apply and rollback to a previously accepted metadata sequence. The metadata signing private key is independently protected from the Android APK signing key. Never treat a GitHub-hosted checksum alone as sufficient proof of publisher authenticity.
4. **Revocation:** The signed revocation ledger has an independently monotonic sequence and identifies forbidden release versions and/or immutable APK hashes, with an issue time and bounded freshness window for *new installation authorization*. Persist the highest accepted ledger sequence to prevent downgrade/replay. Re-fetch the ledger immediately before install. Fail closed if its signature is invalid or freshness cannot be established online; a cached ledger may inform UI offline but does not authorize an install when fresh verification is required. Do not delete the currently installed app; show a warning if its version is revoked. Do not offer revoked assets for installation even if already downloaded.
5. **Downloader:** An explicit user tap starts a job scheduled under Android 16's applicable user-initiated data-transfer rules, with system-visible progress and cancellation. Prefer a user-initiated data-transfer job where its runtime and .NET bindings are verified; if unavailable use a platform-compliant alternative, not a long-running WorkManager worker that silently exhausts Android 16 quota. Persist expected hash, size, release identity, ETag and partial byte count. Resume by HTTP Range only on strong validator match and valid 206 Content-Range; otherwise discard partial and restart. Exponential backoff with jitter and cap for transient 429/5xx/network errors; respect Retry-After/rate limits. Do not blindly retry invalid signatures, hash mismatches or 4xx permanent failures.
6. **Storage:** Check available free storage against APK size plus temporary overhead and migration snapshot needs before starting install. Stage downloads only in app-private storage, never public downloads. Retain one fully verified pending APK at a time; remove obsolete or compromised artifacts immediately, expire incomplete partials after 7 days by default, and clean installed artifacts after confirmation. No health content enters update logs or network payloads.
7. **User-controlled install:** After verification and fresh revocation check, allow install only when no active/paused workout exists. Use Android package installer with explicit user confirmation; guide the user through 'install unknown apps' permission when not granted and handle refusal. Recheck package ID, signer, versionCode and session status immediately before handing APK to the installer. App must never auto-install, auto-downgrade or forcibly restart a workout.
8. **Recovery and migrations:** Android completes APK replacement outside the app's own migration logic. On first post-update start, before any schema change, create a complete verified snapshot of database and essential local metadata in private recovery storage; require sufficient free space and restore validation before continuing. Schema migrations are transactional where supported; if any migration fails, stop normal startup, preserve snapshot and offer safe recovery/diagnostic export. Do not overwrite pre-update snapshot on repeated failed launches. Each published release must contain migration coverage from every explicitly supported historical release. If a truly unsupported old schema exists, block and provide safe backup/export instructions rather than destroy it.
9. **Publisher trust:** GitHub Actions PR and normal build jobs have no production signing access. Protected release environment requires explicit owner approval before signing and publishing. Only accepted stable releases with all checks green can be published. Keep the APK signing key permanent, securely backed up offline in encrypted form; separately protect the metadata signer and signed revocation publishing rights. Publish all required artifacts as one logically complete release; updater rejects incomplete releases. Release replacement/mutation is disallowed; corrections use a new version and revocations.
10. **Failure acceptance fixtures:** `UPD-F01` offline/403/429/5xx -> no crash, cached status and controlled retries; `UPD-F02` partial download ETag change -> restart, never append mismatched bytes; `UPD-F03` altered APK/manifest/signature -> rejection; `UPD-F04` revoked cached APK -> rejection; `UPD-F05` outdated revocation ledger/replay -> fail closed; `UPD-F06` active/paused workout -> no installer launch; `UPD-F07` denied unknown-source install permission -> state intact; `UPD-F08` insufficient disk -> no unsafe migration; `UPD-F09` migration interruption from oldest supported snapshot -> full pre-migration state recoverable; `UPD-F10` direct version skips -> successful idempotent sequential migrations. Record tests on emulator and physical Android 16 device where applicable.

### Invariants and failure rules

1. A recorded set is considered committed only after an acknowledged durable local transaction.
2. A completed session is separate from the routine template from which it was started; editing either never silently alters the other.
3. HR samples are immutable source observations. User corrections alter workout metadata or source attribution, not measured BPM/timestamps; explicit data deletion is distinct.
4. No sensor data => no fabricated HR, HR average or zone time; show `Unavailable` instead.
5. A stopped service may produce an unavoidable gap. Never claim HR was recorded during that interval.
6. The app may have at most one actively recording workout and one active HR source in initial scope.
7. Health Connect permission is revocable; revocation blocks sync, not local workout use.
8. User-created and imported data have different ownership; never update/delete records created by another app.
9. Sync idempotency is based on stable record identity plus monotonically increasing local revision, not timestamp alone.
10. Backup import validates complete archive before modifying existing data. Merge never silently overwrites conflicting IDs.
11. Store absolute UTC instants for samples/start/end, explicit offsets or timezone context for display, and monotonic timer anchors when process alive.
12. All numerical values use explicit units and sensible validation; display unit conversion does not change stored quantities.
13. No GitHub API response or downloaded checksum by itself authorizes installation; trust requires manifest signature, APK signature, verified artifact, fresh revocation state, supported version and user consent.
14. Update downloads shall not terminate or degrade recording; installation shall never start while a workout is active or paused.
15. No schema migration may irreversibly modify the only copy of user data; a complete pre-migration snapshot must exist and be verified.

### Non-functional release budgets and measurement policy

- **Latency (D-022):** cold launch <=3 seconds; acknowledged set save <=200 milliseconds; typical UI navigation <=150 milliseconds. Measure on a physical Android 16 ARM64 device using repeatable warm/cold conditions, defined dataset, and multiple runs; report median and p95. Acceptance requires p95 under the corresponding limit. Exact test hardware is recorded with results.
- **BLE retry (D-022):** after detectable disconnect, the first reconnection attempt begins within 5 seconds while recording remains permitted. Reconnection success time depends on external devices and is not guaranteed.
- **Capture:** a screen-locked 60-minute reference-sensor run must show no **unexplained** pipeline interruption; separately record unavoidable sensor outages and Android process restrictions. HR coverage and gaps must be visible.
- **Durability:** zero lost acknowledged sets under controlled termination/restart; zero duplicate app-owned Health Connect records on repeated identical sync.
- **Battery, memory and multi-year query throughput:** measure on reference hardware and record baselines before release. No fabricated numeric limits. Regressions require review against those baselines.
- **Accessibility:** >=48dp-equivalent controls, 56–64dp primary workout actions, scale-aware layout, screen-reader labels, measured WCAG 2.2 AA contrast thresholds, and non-color state cues tested on Android 16.

## 6. High-level architecture and codebase context

No Kynex repository or current code files were provided, so this is a **proposed** architecture, not a description of implemented components. The future public Kynex repository is the sole official release publisher.

```text
Kynex.Android (Android host, BLE, Health Connect, recording service, notifications, update install/download)
       | implements ports
       v
Kynex.App (shared Avalonia views + ViewModels; observes state, issues commands)
       | calls
       v
Kynex.Core (portable C# domain: workouts, routines, schedules, sets, zones, analytics)
       | uses interfaces
       v
Kynex.Infrastructure (SQLite, backup format, outbox, migrations, data adapters)
```

**Architecture constraint:** Actual dependency direction must keep `Core` independent of `App`, `Android`, database framework and platform implementation. Interfaces should be placed in the innermost consuming layer where stable. Presentation and Android service are separate consumers of the session application layer; the host owns their process wiring. Avoid making a platform service depend on a UI process lifetime.

**Runtime target strategy (D-019):** Prefer .NET 11 for portable components when feasible; a `net10.0-android` Avalonia host is the documented stable fallback until `net11.0-android` succeeds in build, launch, BLE, service and Health Connect tests on Android 16. Shared assemblies referenced from the fallback host must expose a compatible `net10.0` target; use multitargeting only if necessary. Pin exact stable Avalonia/AndroidX versions once compatibility is demonstrated.

**Update boundary:** A portable `ReleaseEligibility` / manifest verifier can live in core/application code without GitHub API types. `GitHubReleaseSource`, Android transfer scheduling, package verification/installer and protected download storage are platform adapters. The publisher (GitHub Actions) is a distinct trust domain; Kynex does not embed a signing private key. Updater state is not coupled to workout-session service state except for an explicit install guard.

**UI design boundary:** XAML views and reusable controls reference token resources defined in `Kynex.App`; platform-specific system bars, Android notifications and launcher icons adapt those tokens without copying styling logic into `Core`. `Core` never depends on typography, colors or UI controls. Design assets/source and screenshots should live with the future project, not in the specification alone.

**Suggested data schema:** `ExerciseDefinition`, `Routine`, `RoutineActivity`, `WeeklyAssignment`, `WorkoutSession`, `SessionActivity`, `StrengthSet`, `CardioEntry`, `HeartRateSample`, `SensorDevice`, `SensorConnectionEvent`, `WorkoutRevision`, `HealthSyncMapping`, `OutboxOperation`, `UserPreferences`, `UpdateState`, `TrustedMetadataSequence`. Update state stores only artifact metadata and verified-cache pointers, never health content. Use stable IDs and foreign keys. HR samples indexed by `(SessionId, TimestampUtc)`; sync mapping by app-owned record identity and record type. Avoid mutable derived metrics as primary data.

**Proposed platform ports:** `IHeartRateSource`, `IWorkoutSessionRepository`, `IHealthRecordSync`, `IWorkoutNotificationController`, `IBackupService`, `IReminderScheduler`, `IClock`, `IReleaseSource`, `IUpdateInstaller`, `IUpdateDownload`.  The interface shapes are not locked; contracts must express failure and cancellation explicitly. Adapters translate Android/Health Connect types to portable value objects.

### Domain model (proposed, requires owner agreement on boundaries)

**Contexts:** Training (owned routines, exercises, sessions, sets), Sensor Capture (BLE source and observations), Analytics (read projections), Health Exchange (Health Connect mappings/outbox), Data Portability (backup and restore), Release Management (trusted update metadata, download, install eligibility). Training is upstream for analytics/export; Sensor Capture is upstream for observations; Health Exchange imports external sessions through translation, never mutating Training-owned source measurements.

**Aggregates:** `WorkoutSession` root controls state and ordered activities; `Routine` root controls reusable content; `ExerciseDefinition` root controls catalog/custom metadata; `WeeklySchedule` controls weekday assignments. A session must preserve snapshots of exercise labels/tracking forms sufficient to interpret history when catalog changes.

**Value objects:** `Weight`, `Repetitions`, `Duration`, `HeartRateBpm`, `MeasurementInstant`, `ZoneDefinition`, `SensorIdentity`, `RecordOwnership` and `SyncRevision`, `ReleaseIdentity`, `ApkIntegrity`, `TrustedSequence` validate units, ranges, identity, release authenticity and provenance.

**Events:** `WorkoutStarted`, `SetCompleted`, `WorkoutPaused`, `WorkoutResumed`, `WorkoutCompleted`, `WorkoutCorrected`, `WorkoutDeleted`, `HeartRateObserved`, `SensorDisconnected`, `SyncRequested`, `HealthRecordSynchronized`, `UpdateDiscovered`, `UpdateVerified`, `UpdateRevoked`.  These are internal notifications/outbox intents, **not** a requirement for event sourcing.

**Glossary / `CONTEXT.md` updates needed when a Kynex repository exists:** `Workout session` = one historical training occurrence; `Routine` = reusable definition; `Activity` = strength exercise or cardio block within a session; `Exercise` = catalog definition; `Set` = one recorded strength effort; `HR sample` = measured BPM/time/source; `Schedule assignment` = optional weekday intent, never a workout; `Kynex-owned` vs `external` Health Connect records.

### Major design risks and mitigations

- **Android background service:** restrictions and OEM battery policies; verify screen-off and process-death behavior on physical device; document non-guarantees.
- **Health Connect adapter:** binding/API version drift and permission revocation; prototype exact operations before wider commitment.
- **BLE sensor diversity:** standard HRS profile support is not sufficient to guarantee WHOOP/Galaxy Watch behavior; test real sensor and preserve no-sensor fallback.
- **SQLite growth:** bounded batch writes, indexes, query tests and archive compression; never discard raw readings merely to speed rendering.
- **Calendar/time boundaries:** display actual local date with stored timestamp/offset; test DST and midnight.
- **Mixed activity Health Connect mapping:** preserve detailed local exercises where external records lack compatible strength-set semantics.
- **Sensitive data in backup:** validate archive paths/size/structure; block zip-slip and decompression bombs, define encryption policy.
- **Supply-chain compromise:** pinned metadata key, pinned APK cert, independent signed revocation with anti-rollback and release environment protection; reject incomplete/modified GitHub releases.
- **Android 16 updater constraints:** download via a user-initiated data-transfer API compatible with job quotas; never assume long-running WorkManager workers are unlimited.
- **Broken upgrade/schema migration:** tested multi-version direct upgrades; pre-migration snapshot before first new-version migration, non-destructive failure path.

## 7. High-level implementation sequence

1. Verify the selected stable Android 16 Avalonia/.NET host using a small BLE, foreground-service, notification and Health Connect compatibility harness; fall back to .NET 10 Android if .NET 11 Android is unsupported.
2. Establish core language and persistence invariants, exercise catalog, routine/session lifecycle, durable set logging and migrations.
3. Add heart-rate capture and safe recovery, rest timer, cardio and background notifications.
4. Add Health Connect ownership-safe sync and selected import, with persisted retry.
5. Add historical correction, analytics, weekly schedule/reminders, local backup and restore.
6. Establish protected, owner-gated GitHub stable release publishing and test signed-manifest/revocation verification, background APK transfer, system installation, and historic-version migrations.
7. Complete accessible visual polish, multi-version device verification, migration/performance/privacy review, independent spec/implementation gates.

This is sequence only, **not** a work breakdown or authorization to implement. Detailed planning begins after specification approval.

## 8. Evidence-based definition of done

All recorded Q-001 through Q-008 and U-01 through U-17 policy choices have owner-confirmed resolutions. The P-001 through P-006 engineering defaults and HC/BK/HR/REC/PERF/UPD contracts are proposed in v0.4 and require owner approval as part of this exact revision. The project is **not implementation-authorized** until an independent reviewer reports no blocking specification findings and the owner explicitly approves this exact complete revision. Hardware and library compatibility remain product release gates; if feasibility invalidates a requirement, revise the spec and obtain fresh approval.

The delivered product meets each `AC-001` through `AC-054` (including normative HC-001, BK-001, HR-001, REC-001, PERF-001 and UPD-001 where referenced) with retained evidence. Minimum evidence package:

- Test fixture ledger with each `R -> AC -> test ID -> result -> version/device` mapping.
- Deterministic unit tests for state transitions, timers, zone integration, analytics, validation and historical correction.
- Database migration and persistence integration tests, including malformed backups and forced termination.
- Physical Android tests for BLE, foreground service, permissions, notifications, lock screen, crash recovery and power behavior.
- Health Connect instrumentation showing idempotent creates/updates/deletes, read-only external imports and denied permissions.
- UI snapshots and accessibility inspection of home, live strength/cardio, exercise selection, rest timer, history edit, progress and settings.
- Privacy/security inspection for sensitive data logging, backup imports, external data transfer and dependency vulnerabilities.
- Verified GitHub release workflow evidence: protected environment approval, stable-only artifact listing, universal APK installation, signature/hash/manifest validation, revocation replay tests, background download/recovery and pre-migration snapshots.
- Update traceability: `R-042` through `R-054` -> `AC-042` through `AC-054` -> `UPD-F01` through `UPD-F10` / build / device / security evidence.
- An independent reviewer report plus an explicit owner approval linked to the exact specification revision.

An API success response alone does not demonstrate that data was durably stored or exported. Confirm persisted state after process restart and on Health Connect read-back.

## Visual identity and UX design appendix — owner-selected direction (draft)

**Status:** The *hybrid direction* and preference for the latest refined mockups are owner-confirmed (D-044, D-045). Token hex values, specific font choice and logo implementation below remain **proposed design defaults**, subject to measurable accessibility and actual-device review. Illustrative image labels or example metrics are not new product requirements. No spec-approved brand asset or existing Kynex codebase has been supplied.

### Brand

- **Name:** Kynex; wordmark **KYNEX** in restrained uppercase sans-serif, balanced letter spacing. Tagline for exploratory/marketing use: **Train. Track. Progress.**
- **Personality:** precise, calm, utilitarian, athletic; no gamification pressure, glass, neon gradients, decorative 3D or excessive cards.
- **Logo concept:** angular, geometrically constructed K with blue primary stroke and neutral counterstroke; exact silhouette/negative space **not locked**. Must remain recognizable at launcher and notification sizes; Android monochrome notification icon must be tested separately.
- **Primary UI direction:** concise information hierarchy on normal screens, full-width prominent buttons where a user acts while exercising.

### Proposed semantic colors (dark-first)

| Token | Hex | Role |
| --- | --- | --- |
| `color.canvas` | `#0B0D11` | Base background |
| `color.surface` | `#171C22` | List rows / grouped sections |
| `color.surface-raised` | `#252D36` | Editable fields / elevated active regions |
| `color.border` | `#475361` | Lines and focus-adjacent separation; contrast must be checked per usage |
| `color.text-primary` | `#F2F5F8` | Primary text and metrics |
| `color.text-secondary` | `#AEB8C4` | Labels and secondary information |
| `color.action` | `#6FA8FF` | Single primary accent, selected controls, links |
| `color.on-action` | `#0B0D11` | Text/icons on primary buttons |
| `color.success` | `#22C55E` | Recorded/completed action, healthy connection |
| `color.warning` | `#F59E0B` | Alerts and appropriate HR-zone labels |
| `color.danger` | `#EF4444` | Errors/destructive actions; **never default for ordinary Finish Workout** |

HR zones use a five-color semantic scale with distinct labels and numerals; color is never the sole indicator. Tokens shall have variants for disabled, pressed, selected and focus states. All final foreground/background combinations require recorded WCAG 2.2 AA contrast measurement before approval. Avoid using status colors merely as decoration.

### Typography, icons, geometry

- **Typography:** Inter is the proposed first choice, with Android/system sans fallback and proper font licensing. Body text regular 400, labels medium 500, headings semibold 600, metric readouts bold 700. No more than two typefaces. Text size must follow OS scaling; do not constrain labels to fixed-height containers.
- **Numeric formatting:** tabular digits for timers, BPM, weights, reps, quantities, chart labels; localized formatting infrastructure, English UI for first release.
- **Icon system:** single open-line icon family, nominal 24dp viewbox, ~2dp visual stroke, consistent caps/joins; descriptive icon-only control names, no emoji. Distinguish heart-rate, cardio, activity, schedule and sync semantically.
- **Spacing:** 4dp rhythm: 4/8/12/16/24/32/48; sections separated more than row content. Prefer ~12dp radius for surface controls; no giant floating pill cards by default.
- **Touch targets:** >=48x48dp; primary workout actions 56–64dp tall with full-width or fixed-bottom presentation when safe-area/keyboard conditions permit. Accessible hit regions must not overlap.

### Screen hierarchy and navigation

| Screen | First priority | Secondary information / actions | Must-have states |
| --- | --- | --- | --- |
| Home | Start scheduled routine or any workout | Weekly overview, recent sessions, sync status | No schedule, no history, offline |
| Workouts | Routines / free logging / repeat | Search, exercise library | No routines, empty search |
| Active strength | Exercise + editable weight/reps + Complete Set | Prior sets, rest timer, compact HR | No HR, paused, editing, long exercise names |
| Active cardio | Elapsed time + current HR/zone + Pause | HR chart, manual distance/resistance, Finish | No sensor, partial HR, paused, no HR zones |
| History | List of finished sessions and filters | View/edit session and provenance | Empty, imported read-only, long list |
| Progress | Exercise selection and time-series comparison | Volume, muscle distribution, cardio/HR zones | No data, missing HR samples, filter empty |
| Settings | Sensor/Health Connect, reminders, backup | About, update checking | Permission denied, disconnected, sync pending |
| Update | New stable release + notes + Download/Install | Verification, progress and retry | Offline, revoked, invalid signature, active workout install guard |

Bottom navigation on main screens should have **Home, Workouts, Progress, History**. Active recording uses a task-focused layout rather than a persistent competing navigation bar. Android back behavior must not silently end or discard an active workout.

### Component library and feedback

Reusable controls: `PrimaryWorkoutButton`, `SecondaryButton`, `SetRow`, `MetricReadout`, `HeartRateStatus`, `RestTimer`, `ZoneScale`, `WorkoutListRow`, `TrendChart`, `StatusMessage`, `ConfirmationDialog`, `EmptyState`, `SkeletonRegion`, `UpdateProgress`. These are conceptual component responsibilities, **not** a mandated class list or module split. Short local actions should not flash loading skeletons; async known-layout content may use skeletons; a measured download should show actual progress.

### Motion and verification

Use motion to explain transitions only (set completion, pause state, zone change, navigation), with reduced-motion alternatives. Never animate the live BPM so that it appears measured when stale. Validate rendered Avalonia Android output, not merely image-generator boards, using DKSTACK's `ui-design`, `ui/index.md`, `ui/visual-verification.md` and `ui/accessibility.md`. Required screen/state/viewport evidence is specified in R-055–R-066. **Visual verification: NOT RUN** — no implemented Android UI exists.

## Terminology changes

No existing Kynex `CONTEXT.md` was supplied. The glossary in Section 6 is a proposed seed. When a project repository exists, reconcile it with owner terminology and record agreed terms in `CONTEXT.md`.

## Research evidence and references

1. DKSTACK write-spec skill and template: https://github.com/daniel-kindl/dkstack/blob/main/skills/write-spec/SKILL.md and https://github.com/daniel-kindl/dkstack/blob/main/skills/write-spec/references/spec-template.md (read 2026-12-03).
2. .NET supported versions: https://dotnet.microsoft.com/en-us/platform/support/policy (read 2026-12-03; .NET 11 stable, 2026-11-10 release).
3. Avalonia 12 breaking changes: https://docs.avaloniaui.net/docs/avalonia12-breaking-changes (read 2026-12-03; documents .NET 10 mobile target).
4. Avalonia platform support: https://docs.avaloniaui.net/docs/supported-platforms (read 2026-12-03; Android support tiers, .NET 10 minimum).
5. Health Connect workout modeling and stable client record identity: https://developer.android.com/health-and-fitness/health-connect/experiences/workouts (read 2026-12-03).
6. Android PackageManager unknown-app install permissions: https://developer.android.com/reference/android/content/pm/PackageManager#canRequestPackageInstalls() (checked 2026-12-03).
7. Android user-initiated transfer jobs: https://developer.android.com/develop/background-work/background-tasks/uidt (checked 2026-12-03).
8. Android 16 long-running WorkManager job quota: https://developer.android.com/develop/background-work/background-tasks/persistent/how-to/long-running (checked 2026-12-03).
9. Android APK signing verification: https://developer.android.com/tools/apksigner (checked 2026-12-03).
10. GitHub REST API releases: https://docs.github.com/en/rest/releases/releases (checked 2026-12-03).
11. DKSTACK UI design and visual verification: https://github.com/daniel-kindl/dkstack/blob/main/skills/ui-design/SKILL.md ; https://github.com/daniel-kindl/dkstack/blob/v1/ui/index.md ; https://github.com/daniel-kindl/dkstack/blob/v1/ui/design-systems.md ; https://github.com/daniel-kindl/dkstack/blob/v1/ui/visual-verification.md ; https://github.com/daniel-kindl/dkstack/blob/v1/ui/accessibility.md (reviewed 2026-12-03).
12. Owner-confirmed Kynex design, visual-direction and updater decisions from this conversation (no external link or separate approved snapshot).

**Evidence limitations:** No Kynex repository, code, physical BLE sensor test, Health Connect instrumentation, Android/Avalonia build or independent reviewer result was available. The eight owner-policy and seventeen updater questions are answered and the hybrid visual direction is owner-selected, but exact visual tokens/logo remain proposed and Android compatibility, downloader/installer validation, publisher secret isolation, benchmark evidence and independent review remain NOT RUN.

## Revision history

| Version | Status | Author/date | Changed IDs/reason | Snapshot | Independent review | Owner approval |
| --- | --- | --- | --- | --- | --- | --- |
| 0.1 | DRAFT - NOT AUTHORIZED FOR IMPLEMENTATION | OpenAI assistant / 2026-12-03 | Initial D-001–D-018, R-001–R-038, C-001–C-009, Q-001–Q-008 | `KYNEX_SPEC_v0.1.md` local draft | NOT RUN | none |
| 0.2 | DRAFT - NOT AUTHORIZED FOR IMPLEMENTATION | OpenAI assistant / 2026-12-03 | Added D-019–D-026, C-010–C-011, R-039–R-041; closed owner questions Q-001–Q-008, updated AC and release evidence | `KYNEX_SPEC_v0.2.md` local draft | NOT RUN | none |
| 0.3 | DRAFT - NOT AUTHORIZED FOR IMPLEMENTATION | OpenAI assistant / 2026-12-03 | Clarified H1-H3, M1-M3 and L1; introduced HC-001, BK-001, HR-001, REC-001, PERF-001 and P-001–P-006 | `KYNEX_SPEC_v0.3.md` local draft | NOT RUN | none |
| 0.4 | DRAFT - NOT AUTHORIZED FOR IMPLEMENTATION | OpenAI assistant / 2026-12-03 | Added owner-confirmed U-01–U-17 as D-027–D-043, C-012–C-017, R/AC-042–054 and UPD-001; GitHub-only releases and updater security/recovery | `KYNEX_SPEC_v0.4.md` local draft | NOT RUN | none |
| 0.5 | APPROVED (owner; independent review NOT RUN) | OpenAI assistant / 2026-12-03 | Added D-044–045, C-018–021, R/AC-055–066, screen/state contracts, tokens and design appendix after owner selected refined hybrid visuals | [Commit a873348b46ed](https://github.com/daniel-kindl/kynex/blob/a873348b46ede1f511eb01ed93635422b5b9fa21/docs/specifications/kynex-v0.5.md) | NOT RUN | Explicit owner approval, 2026-12-03 |
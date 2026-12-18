# Product

<!-- impeccable:product-schema 1 -->

This file records the product facts for design work. The [Kynex specification](docs/specifications/kynex.md) is the authority. When this file and the specification differ, the specification is correct.

## Platform

android

## Users

The primary user is the owner. The owner trains strength and basic indoor cardio, often with the phone in one hand between sets. Other users are possible later, but the first release does not need them (specification section 1).

The user records sets during a workout, looks at history after it, and corrects old workouts. The user must find the primary action fast and touch it without precision.

## Product Purpose

Kynex is the workout logger that you barely notice using. Logging is the product: the user records each set in a second or two and puts the phone away. The database is the long-term asset, so the owner can answer questions with ordinary tools years later. Visualization reads the same data. A workout shows the zone and a short trend of the heart rate, and the history shows the heart rate over time. Wider analysis comes later.

Success means no lost acknowledged sets, no fabricated heart rate in gaps, and every workout flow usable offline. The specification gives the requirements and the journeys with their targets (sections 4 and 5).

## Positioning

- Local first. There is no account, no server and no telemetry. The only network use is the update check and the APK download from GitHub.
- A wearable is only a heart rate source. Kynex uses the standard Bluetooth Heart Rate Service and one preferred sensor.
- The user owns the data. Manual backups can have a password, and restore can merge or replace. Export database saves a plain SQLite copy for other tools.
- Kynex is distributed only through public GitHub Releases as a signed APK. Settings checks for a newer release, downloads it on request and hands it to the Android installer.

## Operating Context

- Training sessions with the phone in one hand.
- The screen can be locked for a full session. A foreground service records, and a notification can pause and resume.
- A heart rate sensor can connect, disconnect or go stale at any time during a workout.
- A workout can start from a routine, as a free workout, or as a repeat of an old workout. The starting values come from the last time.
- Corrections happen later, at rest, on the History screen.

## Capabilities and Constraints

- Native Android app. The UI uses Avalonia with AXAML and compiled bindings. A portable .NET core holds the domain logic.
- The minimum OS is Android 15 (API 35). The project targets ARM64 phones. The reference device is the Galaxy A14 5G (SM-A146P).
- The app is phone first. iOS and desktop deliveries are out of scope.
- English UI only. Each string is a resource, ready for translation.
- The non-goals include GPS, a watch app, social content, coaching, gamification and calorie estimates (specification section 3).
- The app has three destinations: Train, History and Settings (specification section 8).
- The terms in [CONTEXT.md](CONTEXT.md) are the product terms. Use them in the UI copy and in the code.
- The owner chose Inter as the typeface on 2026-12-09.

## Brand Commitments

- The name is Kynex.
- The design is minimal and dark first, with restrained colors and large controls.
- Normal screens have restrained data density. Workout screens have large, ergonomic controls.
- The personality is precise, calm, utilitarian and athletic. There is no gamification pressure, no glass, no neon gradients, no decorative 3D and no excess of cards.
- An ordinary Finish Workout is never shown as a danger action.
- The brand assets are in `assets/brand`. The [brand asset evidence](docs/evidence/brand-assets.md) records their review.

## Evidence on Hand

- Headless UI captures at several widths and font scales. The App tests write them to `tests/Kynex.App.Tests/bin/Release/net11.0/captures`.
- Device evidence and checks in `docs/evidence/`. The [evidence ledger](docs/evidence/ledger.md) traces each requirement.
- All health data in the evidence is synthetic.
- There is no public release, no user, no testimonial and no usage data. Do not invent them.

## Product Principles

1. A set is saved only when the store commits it. The UI never claims a save before that.
2. Show nothing that was not measured. A gap, an unknown value or a stale heart rate stays visible as such. A starting value is never a recorded value.
3. The workout continues without a sensor or a permission.
4. The primary action is large, near the thumb and never hidden by the keyboard.
5. Status never depends on color alone. Each state has text and an icon.

## Accessibility & Inclusion

The primary action is at least 56 dp high, and each touch target is at least 48 by 48 dp (specification section 8). The UI supports TalkBack, the largest Android font scale, keyboard focus, portrait and landscape, and the narrowest supported phone width. Contrast meets WCAG 2.2 AA.

# Product

<!-- impeccable:product-schema 1 -->

This file records the product facts for design work. The [v0.5 specification](docs/specifications/kynex-v0.5.md) is the authority. When this file and the specification differ, the specification is correct.

## Platform

android

## Users

The primary user is the owner. The owner trains strength and basic indoor cardio, often with the phone in one hand between sets. Other users are possible later, but the first release does not need them (specification section 1).

The user records sets during a workout, examines history and progress after it, and corrects old workouts. The user must find the primary action fast and touch it without precision.

## Product Purpose

Kynex is a quick, dependable Android workout logger. It records strength workouts and basic cardio without internet, sensors or Health Connect. It keeps the history that the user owns, and a correction never silently corrupts measurements or analytics.

Success means no lost acknowledged sets, no fabricated heart rate in gaps, and every local workout flow usable offline. The specification gives the full measurable criteria (specification section 2).

## Positioning

- Local first. There is no account, no cloud backend and no server-side analytics (D-018).
- A wearable is only a heart rate source. Kynex uses the standard Bluetooth Heart Rate Service and one preferred sensor (D-009, D-023).
- Health Connect sync knows who owns each record. Kynex exports its own records and imports other sessions as attributed, read-only entries (D-024).
- The user owns the data. Manual backups can have a password, and restore can merge or replace (D-014, D-021, D-025).
- Kynex is distributed only through public GitHub Releases, with signed and verified in-app updates (D-027 to D-043).

## Operating Context

- Training sessions with the phone in one hand (UC-14).
- The screen can be locked for a full session. A foreground service records, and a notification can pause, resume and finish.
- A heart rate sensor can connect, disconnect or go stale at any time during a workout.
- A workout can start from a routine, from the weekday schedule, as a free workout, or as a repeat of an old workout.
- Corrections happen later, at rest, on the History screen.

## Capabilities and Constraints

- Native Android app. The UI uses Avalonia with AXAML and compiled bindings. A portable .NET core holds the domain logic.
- The minimum OS is Android 16 (API 36). The project targets ARM64 phones first. The reference device is a Pixel 9a.
- The app is phone first. Tablets and other platforms are out of scope for v1.
- English UI only. Each string is a resource, ready for translation (D-026).
- The out of scope items include GPS, social features, an AI coach, automatic calories and gamification (specification section 4).
- The terms in [CONTEXT.md](CONTEXT.md) are the product terms. Use them in the UI copy and in the code.
- Open fact: CONTEXT.md refers to a v0.6 specification, but the repository holds only v0.5.
- The owner chose Inter as the typeface on 2026-12-09. The specification still marks the token hex values and the logo geometry as proposed defaults.

## Brand Commitments

- The name is Kynex (D-001).
- The design is minimal and dark first, with restrained colors and large controls (D-017).
- The owner selected a hybrid direction. Normal screens have restrained data density. Workout screens have large, ergonomic controls (D-044).
- The owner selected the refined mockup direction. The mockups show intent only. They do not lock sample data, features or logo geometry (D-045).
- The personality is precise, calm, utilitarian and athletic. There is no gamification pressure, no glass, no neon gradients, no decorative 3D and no excess of cards.
- An ordinary Finish Workout is never shown as a danger action.
- The brand assets are in `assets/brand`. The [brand asset evidence](docs/evidence/brand-assets.md) records their review.

## Evidence on Hand

- Headless UI captures at several widths and font scales. The App tests write them to `tests/Kynex.App.Tests/bin/Release/net11.0/captures`.
- Device evidence and checks in `docs/evidence/`. The [evidence ledger](docs/evidence/ledger.md) traces each acceptance criterion.
- All health data in the evidence is synthetic.
- There is no public release, no user, no testimonial and no usage data. Do not invent them.

## Product Principles

1. A set is saved only when the store commits it. The UI never claims a save before that.
2. Show nothing that was not measured. A gap, an unknown value or a stale heart rate stays visible as such.
3. The workout continues without internet, sensors, Health Connect or permissions.
4. The primary action is large, near the thumb and never hidden by the keyboard.
5. Status never depends on color alone. Each state has text and an icon.

## Accessibility & Inclusion

The specification requires WCAG 2.2 AA contrast, TalkBack support, the largest Android font scale, keyboard focus, portrait and landscape, and the narrowest supported phone width. Touch targets are at least 48 by 48 dp, and primary workout actions are at least 56 dp high (R-056, R-060, R-066).

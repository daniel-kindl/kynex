# Heart rate capture evidence

This record gives the evidence for issue #12, "Capture BLE heart rate". It covers AC-014, AC-015, AC-016, AC-017 and the heart rate part of AC-007 (invariant 3) of the approved Kynex v0.5 specification.

- Date: 2026-12-05.
- Branch: `feat/ble-heart-rate`.
- Run by: the agent on the owner's workstation. Nobody was at the device.
- Data: the checks used a live heart rate broadcast and the smoke app ID `dev.danielkindl.kynex.smoke`. This record keeps no heart rate value, no sensor address and no sensor serial number.

## Summary

| Item | Result |
| --- | --- |
| Portable build with `-warnaserror` | PASS, 0 warnings |
| Portable tests | PASS, 768 of 768 |
| Format check | PASS |
| Android host build with `-warnaserror`, and its format check | PASS |
| Headless UI tests of the heart rate states and the sensor screen | PASS |
| Device flow on the Pixel 9a, Android 17 (API 37) | PASS, after the fix in [Device findings](#device-findings) |
| Smoke harness on the Pixel 9a | PASS, 19 of 19 |
| Standard HRS sensor on Android 16 (API 36) | NOT RUN. No Android 16 device was available. |
| Capture with the screen off or the app in the background | NOT RUN. Issue #13 adds the foreground service. |
| TalkBack speech | NOT RUN |
| Mutation tests | NOT RUN |

## Named wearables

Kynex supports a sensor only through the standard Bluetooth Heart Rate Service (D-023, C-007). This table reports each named wearable alone.

| Wearable | Result | Detail |
| --- | --- | --- |
| WHOOP 5.0, heart rate broadcast on | Supported with the broadcast on | The sensor screen found it with the 0x180D scan filter. Kynex connected, showed live values, stored samples, followed Bluetooth off and reconnected with no user input. With the broadcast off, the WHOOP does not advertise the Heart Rate Service, and Kynex cannot find it. |
| Galaxy Watch 7 | Untested | The check did not turn on a heart rate broadcast on the watch. The record does not claim support. |

## Automated tests

| Behavior | Criteria | Tests |
| --- | --- | --- |
| Each HRS notification becomes one sample with the phone receipt time and the source, in arrival order. The receipt time is the time of the notification, not the time of the write. | AC-014, AC-016 | `HeartRateCaptureTests`, `HeartRateCaptureStoreTests` |
| A truncated payload gives no sample and counts as invalid. A value with no contact or outside 20 to 300 bpm is stored, but not shown. | AC-014, AC-017 | `HeartRateCaptureTests` |
| The preferred sensor is saved, found at the next start and forgotten. A manual selection closes the old sensor, writes a source change and saves the new sensor as preferred. | AC-015 | `HeartRateCaptureTests`, `HeartRateLedgerTests`, `HeartRateScreenTests` |
| No sample for 5 s marks the value stale. A disconnect writes a gap and reconnects at once, then every 5 s. A link that the phone loses with no callback ends after an availability change or 15 s of silence. | AC-016, AC-017 | `HeartRateCaptureTests` |
| Permission off and Bluetooth off are shown and written once. The workout goes on. The capture starts when the source is available again. | AC-017 | `HeartRateCaptureTests`, `HeartRateScreenTests` |
| The ledger of a session is ordered, belongs to one session and cannot change. A set edit does not change it. Schema 11 migrates to schema 12. | AC-007, AC-016 | `HeartRateLedgerTests` |
| Each heart rate state and the sensor screen meet the target rules, have names, show a number only when live and fit with 200% text. | AC-017 | `HeartRateViewTests`, `HeartRatePanelTests` |
| The log has connection outcomes, status changes and counts. It has no value, no address, no name and no payload. | Observability | `HeartRateCaptureLogTests` |

## Device checks

Device: Pixel 9a, Android 17 (API 37). App: a Release build with the app ID `dev.danielkindl.kynex.smoke`.

| Step | Result |
| --- | --- |
| With no permission, the sensor screen shows Allow Bluetooth. The system dialog opens. After Don't allow, the workout shows "No heart rate sensor is connected" and goes on. | PASS |
| With the permissions granted, the sensor screen finds the WHOOP 5.0 broadcast. | PASS |
| After the user selects the sensor, the cardio card shows a live value and the name of the sensor. | PASS |
| With Bluetooth off, the card shows "Bluetooth is off. Kynex does not record heart rate." | PASS |
| With Bluetooth on again, the capture reconnects and shows a live value with no user input. | PASS |
| Discard stops the capture. | PASS |

The log of the device run had these events, in this order:

1. The status went from `Idle` to `Connecting`.
2. The connect attempt was `Connected`. The status went to `Connected`, then to `Live`.
3. With Bluetooth off, the status went to `BluetoothOff`.
4. With Bluetooth on, the status went to `Connecting`. The next connect attempt was `Connected`.
5. The status went to `Connected`, then to `Live`.
6. At the stop, the counts were `valid=55 invalid=0 stored=55 connectAttempts=2`.

No event had a value, an address or a name.

### Device findings

1. Bluetooth off closed the GATT link with no disconnect callback. The capture kept the dead connection, showed "No recent reading" and did not reconnect. Fixed in commit `fix(core): close a heart rate link that the phone lost silently`, with two new tests. The device run above is after the fix.
2. At 320 dp, the cardio value "Unavailable" broke inside the word. The value now shrinks to fit and does not wrap.

## Visual checks

The headless tests write a capture of each state to `tests/Kynex.App.Tests/bin/Release/net11.0/captures`. The agent looked at the live, stale, reconnecting and permission states. The agent also looked at the sensor screen at 320 dp, 411 dp, in landscape and with 200% text. The agent also looked at the device screens for the live, Bluetooth off, no sensor and permission states.

# Android host compatibility evidence

This record gives the evidence for issue #6, "Prove the Android host on device". It covers AC-037 and AC-038 of the approved Kynex v0.5 specification.

- Date: 2026-12-04.
- Device revision: commit `f47905e` on branch `test/android-host-compat`. The last net11 device run used this commit. Later commits change only documentation.
- Fallback revision: the net10 runs used commit `e1bd3e1`.
- Run by: the agent on the owner's workstation, with the owner at the device.

## Summary

| Item | Result |
| --- | --- |
| Selected host `net11.0-android` on the reference device | PASS, 18 of 18 checks |
| Fallback host `net10.0-android` on the reference device | PASS, 17 of 17 checks (before the cleanup check existed) |
| Physical Android 16 (API 36) ARM64 device | NOT RUN |
| Android 16 (API 36) emulator | NOT RUN |
| Core build and tests without the Android SDK | PASS |
| Portable dependency boundary | PASS |
| Locked restore | PASS |
| License audit | PASS |
| Security audit | PASS |

## Reference device

The owner selected a Pixel 9a as the reference device. The device runs Android 17 (API 37). The plan asked for an Android 16 ARM64 device. API 37 is above the API 36 minimum, so the device does not prove the minimum OS.

| Property | Value |
| --- | --- |
| Model | Pixel 9a |
| Android | 17 (API 37) |
| Build | CP4A.261105.040.A1 |
| ABI | arm64-v8a |
| Heart rate source | WHOOP 5.0 with heart rate broadcast on |

The WHOOP 5.0 advertised the standard Heart Rate Service. The check used it only as a standard HRS source. This record does not claim WHOOP compatibility (D-049, C-007).

## Runtime decision

On 2026-12-04 the owner selected .NET 11 for all projects. Kynex.Core, Kynex.Core.Tests and Kynex.Android target .NET 11. `global.json` pins SDK 11.0.100.

D-019 asked for Android 16 evidence before the move to `net11.0-android`. That evidence is NOT RUN. The owner accepted the API 37 reference device evidence in its place.

On the reference device, net11 started in about half the time of net10. The net11 APK is about 52% larger. The fallback runs below show the comparison. The repository no longer builds the net10 host.

## Owner decisions

The owner made these decisions in the session for issue #6 on 2026-12-04.

| Decision | Result |
| --- | --- |
| Reference device | Pixel 9a on Android 17 (API 37). Android 16 evidence is NOT RUN and accepted. |
| Heart rate source | WHOOP 5.0 heart rate broadcast. |
| Health Connect scope | Write, read by own ID and delete one synthetic record. Approved later in the session: before the insert, read the smoke app's own heart rate records of the last 30 days, with the smoke app as the only data origin, and delete those with a `kynex-smoke-` client ID. |
| Emulator | Do not use it. It makes the workstation slow. |
| Runtime | .NET 11 for all projects. |
| Application ID | `dev.danielkindl.kynex`, the pattern of Folium and Ocho. |
| Avalonia telemetry | Opt out in CI and in the smoke script. |
| Package versions | Update everything to the latest stable version. This includes Node.js 26.14.0 LTS for the repository checks. Keep the transitive set that Avalonia selects. |
| Package management | Central package management in `Directory.Packages.props`. |
| UI and code style | Write each UI in AXAML. Use a strict `.editorconfig`, as in Folium. |
| Analyzers | Add Meziantou.Analyzer and Roslynator. A build has 0 warnings and 0 format findings. |
| Dependabot | Group the updates. |

## Toolchain

| Component | Selected (.NET 11) | Fallback (.NET 10), compared only |
| --- | --- | --- |
| .NET SDK | 11.0.100 | 10.0.404 |
| Android workload | 37.2.31 | 36.1.118 |
| Target framework | `net11.0-android` (API 37) | `net10.0-android` (API 36) |
| Runtime in the APK | CoreCLR with JIT | Mono with profiled AOT |
| Android SDK platform | android-37.0, revision 2 | android-36, revision 2 |

Both used build-tools 36.0.0, platform-tools 37.0.3 and OpenJDK 21.0.13. The minimum OS is API 36 (`SupportedOSPlatformVersion` 36). The application ID is `dev.danielkindl.kynex`. It follows the `dev.danielkindl.<app>` pattern of the owner's Folium and Ocho apps.

## Packages

The host uses these direct packages. All versions are stable and pinned in `packages.lock.json`.

| Package | Version | License |
| --- | --- | --- |
| Avalonia.Android | 12.2.1 | MIT |
| Avalonia.Fonts.Inter | 12.2.1 | MIT for the package. The Inter typeface in it uses the SIL Open Font License 1.1. |
| Avalonia.Themes.Fluent | 12.2.1 | MIT |

Important transitive packages:

| Package | Version |
| --- | --- |
| Avalonia, Avalonia.Skia, Avalonia.HarfBuzz | 12.2.1 |
| Avalonia.BuildServices | 12.0.0 |
| SkiaSharp | 3.119.4 |
| HarfBuzzSharp | 8.3.1.3 |
| Xamarin.AndroidX.AppCompat | 1.7.1.3 |
| Xamarin.AndroidX.Core | 1.17.0.2 |
| Xamarin.Kotlin.StdLib | 2.3.10.1 |

Central package management sets the direct versions in `Directory.Packages.props`. On 2026-12-04 each direct package, the .NET SDK, the Android workload and the GitHub Actions pins were at their latest stable versions. Some transitive packages have newer releases, for example SkiaSharp 4.159 and Xamarin.Kotlin.StdLib 2.4.21. The owner decided to keep the transitive set that Avalonia 12.2.1 selects. The project does not pin transitive packages.

All projects use two build-time analyzers: Meziantou.Analyzer 3.0.344 (MIT) and Roslynator.Analyzers 5.0.1 (Apache-2.0). They are private assets, so they are not in the APK. The Core counts below include only these two packages.

The test project uses xunit.v3.mtp-off 4.0.3, xunit.runner.visualstudio 4.0.1 and Microsoft.NET.Test.Sdk 18.12.0. The `mtp-off` package keeps the VSTest runner, so the CI test command does not change.

### License audit

The audit read the license of each locked package from its NuGet specification.

| Project | Packages | Licenses |
| --- | --- | --- |
| Kynex.Android | 79 | 18 MIT, 1 Apache-2.0, 60 MIT AND Apache-2.0 |
| Kynex.Core.Tests | 18 | 8 MIT, 10 Apache-2.0 |
| Kynex.Core | 2 | 1 MIT, 1 Apache-2.0 |

All licenses allow distribution of the APK.

### Security audit

`dotnet list package --vulnerable --include-transitive` found no vulnerable package in Kynex.Android or Kynex.Core.Tests. NuGet audit is on for all projects (`NuGetAuditMode` is `all`).

## Smoke checks

Run `scripts/android-smoke.sh`. The script builds a Release APK, does a clean install, launches the harness and reads the results from logcat. The harness logs only check outcomes. It does not log heart rate values (C-004).

| Check | What it proves | net11 | net10 |
| --- | --- | --- | --- |
| `launch.activity` | The Avalonia activity starts. | PASS | PASS |
| `launch.cold_start` | One cold start is 3000 ms or less. | PASS, 455 ms | PASS, 898 ms |
| `permission.notifications` | The notification permission is granted. | PASS | PASS |
| `permission.bluetooth` | The scan and connect permissions are granted. | PASS | PASS |
| `permission.health` | Heart rate read and write permissions are granted. | PASS | PASS |
| `service.foreground` | A `connectedDevice` foreground service starts. | PASS | PASS |
| `notification.posted` | The foreground notification is visible. | PASS | PASS |
| `notification.actions` | The notification has pause, resume and finish actions. | PASS | PASS |
| `ble.scan` | The service finds a 0x180D advertiser. | PASS | PASS |
| `ble.connect` | GATT connects and discovers services. | PASS | PASS |
| `ble.subscribe` | Notifications on 0x2A37 are on. | PASS | PASS |
| `ble.measurement` | Core decodes 5 measurements with no invalid packet. | PASS | PASS |
| `healthconnect.available` | The framework Health Connect manager is available. | PASS | PASS |
| `healthconnect.cleanup` | The app removes the synthetic records that earlier runs left. | PASS | NOT RUN, the check did not exist |
| `healthconnect.insert` | The app writes one synthetic heart rate record. | PASS | PASS |
| `healthconnect.read` | The app reads its record back by client ID. | PASS | PASS |
| `healthconnect.delete` | The app deletes its record. | PASS | PASS |
| `service.stop` | The service stops and removes its notification. | PASS | PASS |

The owner answered the real permission prompts in a net10 run and in a net11 run. The last run of each framework used `--grant`, which grants the permissions with `pm grant`. The last net11 run used commit `f47905e`. It includes the AXAML view, the strict analyzers and the review fixes. A device screenshot from the run at `6b4187a` showed the AXAML view with each result. The view did not change after that run.

The cold start value is one smoke sample on one device. It is not the D-022 measurement, which needs repeated runs and a percentile.

Smoke builds use the application ID `dev.danielkindl.kynex.smoke`. The clean install of the script can then never remove the data of a real install.

The Health Connect check writes only a synthetic record with a `kynex-smoke-` client ID. It reads that record back by its client ID and deletes it. Before the insert, the `healthconnect.cleanup` check removes each earlier `kynex-smoke-` record of the smoke app. The probe also does this after an insert failure, and the next run's cleanup check removes what it could not. Health Connect keeps the records of an uninstalled app, so the probe finds them in Health Connect, not in app storage. The read uses the smoke app as its only data origin, so it returns no records of other apps. It covers the last 30 days and reads each page of results. The owner approved this scope. A run with more than one page of leftover records did not happen.

A device run proved the cleanup. A temporary build that did not delete its record ran first and left one synthetic record. That build was not committed. The script run at `f2e07bd` then did a clean install and reported `earlier records removed=1`. Its delete check passed. The run at `f47905e` reported `earlier synthetic records removed=0`, so no record was left.

| APK | Size | SHA-256 |
| --- | --- | --- |
| net11, commit `f47905e` | 40,922,369 bytes | `a64aaea8ea3575df47b4c03eb4b3c3cd02900afdcef7590e4a011f22531b1d09` |
| net10, commit `e1bd3e1` and the later fallback run | 26,858,317 bytes | `6a6b5336813771eda46d908bb54740b2551c6249725cce29dd8754a6bafededb` |

## Portable core

The `Verify` CI job builds and tests `Kynex.slnx` on a runner without the Android workload. `Kynex.slnx` contains only Kynex.Core and Kynex.Core.Tests. The Android host stays outside it. A separate `Android host` CI job builds and checks the host with a pinned workload set.

`PortableDependencyTests` checks two allowlists:

- Kynex.Core references only assemblies of the .NET shared framework.
- The Core lock file contains only the two build-time analyzer packages.

Red checks proved that both tests fail when Core uses `Microsoft.Data.Sqlite.Core`, and when Core uses `System.Reactive`, a package whose name starts with `System`.

Core now contains `HeartRateMeasurement`. It decodes the Heart Rate Measurement characteristic (0x2A37). Unit tests cover 8-bit and 16-bit values, sensor contact, energy expended, RR intervals and truncated packets. The plan gives the decoder to issue #12. It is here so that the host uses Core on the device. Issue #12 builds on it.

## Findings

1. Android 17 (API 37) makes `BluetoothDevice.ConnectGatt(Context, bool, BluetoothGattCallback, BluetoothTransports)` obsolete. The net11 build failed with CA1422. The host now uses `ConnectGatt(BluetoothGattConnectionSettings, IExecutor, BluetoothGattCallback)` on API 37 and later. It keeps the old overload for API 36. The API 36 branch did not run on a device.
2. `Avalonia.BuildServices` sends anonymous build telemetry to Avalonia on each build. It runs only at build time and is not in the APK. A build without an Avalonia license can opt out with the environment variable `AVALONIA_TELEMETRY_OPTOUT=1`. The owner selected the opt-out. CI and `scripts/android-smoke.sh` set it. The README tells developers to set it. Builds in this session before the opt-out sent telemetry.
3. `SQLitePCLRaw.lib.e_sqlite3` 2.1.11 has a high severity advisory, GHSA-2m69-gcr7-jv3q. The current `Microsoft.Data.Sqlite` 10.0.0 package brings it in. Issue #7 (increment 2) must select a SQLite package set without this advisory. Resolved in #7: `Microsoft.Data.Sqlite` 11.0.0 brings SQLite 3.53.4 through `SQLitePCLRaw` 3.0.5, outside the advisory range. The vulnerability check reports no advisory.
4. The sensor reported `SensorContact.NotSupported`. The persistence work must not require a contact flag.

## Not run

| Item | Reason |
| --- | --- |
| Physical Android 16 (API 36) ARM64 device | No such device. The owner selected the Pixel 9a on Android 17 as the reference device. |
| Android 16 (API 36) emulator | The emulator made the workstation slow. The owner stopped the run. |
| Notification action handling | The actions exist but do nothing yet. AC-019 covers them in #13. |
| Screen-off recording, reconnect, battery | Out of scope for this increment. AC-014 and AC-018 cover them. |
| Visual verification | NOT RUN. The harness screen is a temporary check list, not a product screen. A device screenshot showed the AXAML view. The other visual checks did not run. |

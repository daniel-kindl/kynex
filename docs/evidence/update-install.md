# Update install evidence

This record gives the evidence for issue #22, "Guard installation and upgrades". It covers AC-043, AC-048, AC-049 and AC-050 of the Kynex v0.6 specification in issue #5, and UPD-001 steps 6 to 8. It also covers the fixtures UPD-F04 to UPD-F10 where they apply to the installation. The decisions are in the [plan of issue #22](https://github.com/daniel-kindl/kynex/issues/22#issuecomment-7473948036).

- Date: 2026-12-07.
- Branch: `feat/22-guard-installation`.
- Run by: the agent on the owner's workstation.
- Data: synthetic only. The tests make their stores, their signing key and their APK bytes at run time. No production private key exists in the repository, in a test or in this record.

## Summary

| Item | Result |
| --- | --- |
| Portable build with `-warnaserror` | PASS, 0 warnings |
| Portable tests | PASS. See the pull request for the count of the final run. |
| Format check with `--severity info` | PASS |
| Android host build with `-warnaserror`, and its format check | PASS. The merged manifest has `REQUEST_INSTALL_PACKAGES` and the receiver `dev.danielkindl.kynex.InstallStatusReceiver` with `exported="false"`. |
| Update screen and recovery view captures | PASS. See [Captures](#captures). |
| Install with the production key | NOT RUN. The production keys are pinned since #82, but no stable release is published yet. A direct update needs an installed release signed with the production key and a newer published release, so it needs two releases. |
| Device checks on Android 16: UPD-F06 to UPD-F10 with test-signed APKs, the "install unknown apps" denial, a cancel in the Android installer, and a direct update from an installed release | NOT RUN. The Pixel 9a reference device was not connected. The connected device runs API 35 and cannot install Kynex, because the min SDK is 36. No emulator was started. No Kynex release exists yet, so no installed release can update. |
| TalkBack on a device | NOT RUN, for the same reason. |
| Mutation tests with Stryker.NET | NOT RUN. |

## Automated tests

| Behavior | Criteria | Tests |
| --- | --- | --- |
| Install hands the pending APK to the installer only after a manual check that completes online with a fresh ledger that is not cached and offers the same manifest digest. The check fetches the ledger again. | AC-048, UPD-F05 | `UpdateInstallTests` |
| An active or paused workout refuses Install and never calls the installer, also when the workout opens during the checks. A workout that opens after the handoff stops the Android confirmation. After the workout ends, Install works. The update screen shows why Install waits and has no Install button. | AC-049, UPD-F06 | `UpdateInstallTests`, `UpdateScreenTests`, `UpdateViewTests` |
| A stale ledger, a failed check, a newer release and no pinned key refuse Install. A revoked release is deleted. | AC-043, UPD-F04, UPD-F05 | `UpdateInstallTests` |
| A file that changed after the download is deleted and not installed. | UPD-F03 | `UpdateInstallTests` |
| An APK that Android cannot read, or with another application ID, version name, version code, min SDK, signer or a second signer, is deleted and not installed. | AC-043 | `UpdateInstallTests` |
| An installed version code that reaches the pending APK removes it. | AC-043 | `UpdateInstallTests` |
| The free space must hold the APK and the recovery copy of the next start. One byte less refuses Install. | UPD-F08 | `UpdateInstallTests` |
| When Android does not allow Kynex to install apps, Install keeps the pending APK and the screen opens the Android setting. After the user allows it, Install works. | AC-048, UPD-F07 | `UpdateInstallTests`, `UpdateScreenTests`, `UpdateViewTests` |
| A cancel or a failure of the Android installer keeps the pending APK and shows the result. | AC-048 | `UpdateInstallTests`, `UpdateScreenTests` |
| The pending file can be read again for the check. A missing file gives the store failure. | AC-043 | `FileUpdateDownloadStoreTests` |
| Before the first schema step of an update, the open makes a recovery copy and checks it: integrity, schema version, tables and row counts. A new store and a current store make no copy. | AC-050 | `MigrationSnapshotTests` |
| A failed step keeps the full state from before the update in the copy, and the old schema opens a copy of it. A second failed start keeps the first copy. A marker that stayed after a completed update does not keep an old copy. A successful start ends the pending update, and the next update replaces the copy. | AC-050, UPD-F09 | `MigrationSnapshotTests` |
| Too little free space, or a copy that cannot be made, stops the update before any schema step. The store does not change. | UPD-F08 | `MigrationSnapshotTests` |
| From each schema version 1 to 19, one open reaches schema 20, the integrity check and the foreign key check pass, and a second open changes nothing. A store at schema 1 keeps its logged sets. | AC-050, UPD-F10 | `MigrationSnapshotTests` |
| The recovery view tells why the store does not open, saves the recovery copy to a picked file, shows the result, and tries again. Data from a newer version offers no new try. | AC-050 | `StoreRecoveryTests`, `StoreErrorViewTests` |
| Each new control is at least 48 x 48 dp and has a name. No text is cut off at 320 dp, at 411 dp, in landscape and with 200% text. | AC-059, AC-060 | `UpdateViewTests`, `StoreErrorViewTests` |
| The install log has the release tag and the category, and the snapshot log has the outcome and the schema version. No path, no workout data. | Observability | `UpdateDownloadLogTests`, `MigrationSnapshotTests` |

The new log events are 88 `StoreSnapshot`, 89 `StoreSnapshotFailed`, 90 `UpdateInstallFailed` and 91 `UpdateInstallHandedOff`.

The supported historical schemas are the schema versions of this repository. No Kynex release exists yet, so no release fixture exists. The first release adds its schema to these tests.

## Captures

The App tests write frame captures to `tests/Kynex.App.Tests/bin/Release/net11.0/captures`. The agent looked at each capture. These are copies of some of them.

![The update screen with a verified APK, 320 dp](update-install/Update-ready-320x640-100.png)

![Install waits during a workout, 320 dp](update-install/Update-install-blocked-320x640-100.png)

![Android does not allow installs, 320 dp, 200% text](update-install/Update-install-permission-320x640-200.png)

![The Android installer asks the user, 320 dp](update-install/Update-install-handed-off-320x640-100.png)

![The APK did not match and was deleted, 320 dp](update-install/Update-install-failed-320x640-100.png)

![A failed update with the recovery copy, 320 dp](update-install/StoreError-UpdateFailed-320x640-100.png)

![Too little free space for the update, 320 dp](update-install/StoreError-LowStorage-320x640-100.png)

![Data from a newer version, 320 dp](update-install/StoreError-NewerData-320x640-100.png)

## Device checks to run

Run these on the Pixel 9a after the owner pins a test key, with two test-signed APKs of the same signer:

1. Install the older APK, log a workout, download the newer one. Start a workout: Install update must wait. Finish it: Install update must work (UPD-F06, AC-049).
2. Deny "install unknown apps" for Kynex, tap Install update: the guidance and Open settings show, and the download stays (UPD-F07).
3. Cancel the Android installer: the app, the data and the download stay (AC-048).
4. Confirm the installer: the new version starts, makes the recovery copy and shows the workouts (AC-050, UPD-F10).

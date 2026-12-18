# In-app updater

Device evidence for R20 to R23 of the [specification](../specifications/kynex.md).

- Date: 2026-12-18.
- Device: SM-A146P, Android 15.
- Build: `9c6becf`, Release, with the app ID `dev.danielkindl.kynex.smoke` and the debug key. The app of the owner stayed untouched.
- GitHub: the latest release was `v0.2.0` with `kynex-0.2.0.apk`, 58,372,052 bytes, and a SHA-256 digest.

## Real GitHub

The build had version 0.1.1 (version code 101).

| Step | Result |
| --- | --- |
| Launch | PASS. The launch check found 0.2.0, and the Settings tab showed the dot. |
| Settings, Updates | PASS. "Kynex 0.2.0 is available." and Update to 0.2.0. |
| Update without the install permission | PASS. Kynex opened the Android setting "Install unknown apps" for Kynex and asked the user to allow it. |
| Update after the permission | PASS. The download showed 40% and then 98%. The file passed the size and digest checks. |
| Verification | PASS. Kynex refused the file, because its package `dev.danielkindl.kynex` is not the test app: "The downloaded file is not this version of Kynex. Kynex deleted it." |

## Installer handoff

A release of the production key cannot update a build of the debug key. So this run replaced only the GitHub source with a local file, in a temporary build that was never committed. The verification, the installer session and the status receiver were the code of `9c6becf`.

| Step | Result |
| --- | --- |
| Offer | PASS. A build 0.1.2 offered 0.2.1, an APK of `9c6becf` with the same app ID and key. |
| Handoff | PASS. The Android installer asked "Do you want to update this app?". |
| Cancel | PASS. Settings showed "The update was cancelled. Kynex did not change." and offered the update again. |
| Update | PASS. After Update, Play Protect asked to scan the unknown debug app. After "Install without scanning", Android installed 0.2.1 (version code 201). |
| After the update | PASS. Check for updates on 0.2.1 against GitHub said "Kynex is up to date." |

## Manual redirects

Build `414fcdc` follows the download redirects by hand. The run against the real release repeated on the device. The download showed 23% and then 78% and passed the size and digest checks. It ended with the same refusal of the wrong package.

## Not run on the device

- The workout guard. `UpdaterTests` and `UpdateScreenTests` cover it.
- A download failure and Cancel during a download. `GitHubApkDownloadTests`, `UpdaterTests` and `UpdateViewTests` cover them.
- An update with the production key. It needs a release after this change.

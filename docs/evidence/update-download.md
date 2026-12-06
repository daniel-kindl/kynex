# Update download evidence

This record gives the evidence for issue #21, "Download APKs on request". It covers AC-045, AC-046 and AC-054 of the Kynex v0.6 specification in issue #5, and UPD-001 step 5. Issue #22 adds the installation, so the installer checks are not part of this record. The decisions are in the [plan of issue #21](https://github.com/daniel-kindl/kynex/issues/21#issuecomment-7448944247).

- Date: 2026-12-06.
- Branch: `feat/21-download-apks`.
- Run by: the agent on the owner's workstation.
- Data: synthetic only. Each test makes its signing key and its APK bytes at run time. No production key exists in the repository, in a test or in this record.

## Summary

| Item | Result |
| --- | --- |
| Portable build with `-warnaserror` | PASS, 0 warnings |
| Portable tests | PASS. See the pull request for the count of the final run. |
| Format check with `--severity info` | PASS |
| Android host build with `-warnaserror`, and its format check | PASS. The merged manifest has `RUN_USER_INITIATED_JOBS` and the job service with `BIND_JOB_SERVICE`. |
| Read-only range check of the GitHub asset host | PASS. See [Range check](#range-check). |
| Update screen and banner captures | PASS. See [Captures](#captures). |
| Download with the production key | NOT RUN. The owner has not pinned a production key, so the check returns `NotConfigured`, sends no request, and the update screen says that updates are not set up. |
| Device check of the job: interruption, network loss, stop in the task manager, process restart and resume on Android 16 | NOT RUN. The Pixel 9a must not be used for this task. The other device runs API 35 and cannot install the app. No emulator was started. |
| Notification check on a device | NOT RUN, for the same reason. |
| Mutation tests with Stryker.NET | NOT RUN. |

## Automated tests

| Behavior | Criteria | Tests |
| --- | --- | --- |
| A scheduled or manual check never starts a download. Only Download stores the consent and schedules the job, once. With no request, the job downloads nothing. | AC-045 | `UpdateCenterTests`, `UpdateScreenTests`, `UpdateDownloadEndToEndTests` |
| Before the transfer, a manual check must complete with a fresh ledger that is not cached, and offer the same manifest digest. A stale, invalid or failed ledger, a revoked release, a newer release or no pinned key refuses the download. | AC-046, plan D1 | `UpdateCenterTests` |
| Home shows a banner for a new version and keeps the workout actions. Not now hides it for that version, also after a restart. A newer version shows it again. | AC-045 | `UpdateScreenTests`, `UpdateCenterBannerTests` |
| The notification is off by default. When the user turns it on, Kynex posts it once per version, and not for a dismissed version. A tap opens the update screen once. | AC-045 | `UpdateCenterBannerTests`, `WorkoutAppTests` |
| The release notes are plain text with no control characters, at most 8000 characters, and the cut never splits a surrogate pair. The cached candidate keeps them. | AC-045 | `ReleaseNotesTests`, `UpdateScreenTests` |
| A download becomes ready only when the size and SHA-256 match. A wrong hash or a long body removes the file and does not retry. | AC-046 | `UpdateDownloaderTests` |
| A network failure, an early end of the body or a stop keeps the partial file, and the next run resumes it with `Range` and `If-Range`. A resume uses only the bytes that the record confirms. A changed or weak ETag, a 200, a 416 or another range starts again from byte 0 and never appends. | AC-046 | `UpdateDownloaderTests`, `GitHubApkSourceTests`, `UpdateDownloadEndToEndTests` |
| Offline, 429 and 5xx retry with backoff and jitter, at most 5 attempts. `Retry-After` sets the delay, and a wait longer than 15 minutes stops the run. Another failure does not retry. | AC-046 | `UpdateDownloaderRecoveryTests`, `GitHubApkSourceFailureTests` |
| Too little free space sends no request and keeps the partial file. A write failure removes the partial file. | AC-046, AC-054 | `UpdateDownloaderRecoveryTests` |
| A cancel by the user removes the partial file, the consent and the job. An interruption keeps the consent for the resume. | AC-046 | `UpdateCenterTests`, `UpdateDownloaderRecoveryTests`, `UpdateScreenTests` |
| At the app start, a download that the user asked for and that no run works on is resumed: Kynex waits for a pending job, or schedules the job again. When Android refuses the job, the screen says to tap Download. When the user ended the app (Task Manager, force stop or a swipe from Recents) and no job waits, Kynex keeps the partial file, clears the consent and waits for a tap, also at later starts. A start never schedules the job again while it runs, or when the APK is verified. | AC-046, plan D6 | `UpdateCenterRecoveryTests`, `UpdateCenterConcurrencyTests` |
| When the cleanup removes a download because it expired, or because the release is installed, revoked or no longer offered, the consent for that release goes too, and a waiting job is cancelled, with no failure shown. A new download needs a new tap. The consent for another release stays. | AC-054, UPD-001 steps 5 and 6 | `UpdateCenterRecoveryTests` |
| A schema step opens the update state file outside the connection pool, so it reads the current schema. The migration test passed 20 of 20 runs on 2 CPUs after the fix and failed 20 of 20 before it. | AC-044 | `SqliteUpdateStateStoreTests` |
| A check or an app start during a transfer does not wait for the transfer. An app start does not bring back a consent that the transfer cleared. Two preference changes at the same time keep both. | AC-046 | `UpdateCenterConcurrencyTests` |
| A partial record whose partial file is gone is removed, with the memory store and with the file store. | AC-054 | `UpdateDownloaderCleanupTests`, `FileUpdateDownloadStoreTests` |
| Turning on the notification asks for the notification permission. After Not now, a free workout starts. | AC-045 | `UpdateCenterRecoveryTests`, `UpdateScreenTests` |
| A partial file older than 7 days expires. A revoked, obsolete or installed pending APK is removed. A file with no record and a record with no file are removed. At most one pending APK stays, also after a restart. | AC-046, AC-054 | `UpdateDownloaderCleanupTests`, `UpdateCenterBannerTests`, `UpdateDownloadEndToEndTests` |
| The request goes only to the release download path of the pinned repository on `github.com`, follows only allowed redirects, and has no `Authorization` header. A body that stops sending fails after 30 seconds. | AC-054 | `GitHubApkSourceTests`, `GitHubApkSourceFailureTests` |
| The download record and the preferences survive a restart. A damaged file gives no record or the defaults. | AC-046 | `FileUpdateDownloadStoreTests`, `FileUpdatePreferencesStoreTests` |
| The log has the tag, the attempt, the category, the delay and the reason. It has no URL, ETag, path or exception text. | AC-054, observability | `UpdateDownloadLogTests`, `UpdateDownloadEndToEndTests` |
| Each control is at least 48 x 48 dp and has a name. With 200% text, no text is cut off, at 320 dp, 411 dp and in landscape. | AC-059, AC-060 | `UpdateViewTests` |

The log events are 64 `UpdateDownloadRetry` (Debug), 65 `UpdateDownloadRestarted`, 66 `UpdateDownloadFinished`, 67 `UpdateDownloadRefused`, 68 `UpdateDownloadCleanedUp`, 69 `UpdateHostFailed`, 70 `UpdateTransferRecovered`, 71 `UpdateTransferJobStarted` and 72 `UpdateTransferJobStopped`. Event 72 has the Android stop reason.

## Range check

The check used unauthenticated GET requests with no token, on 2026-12-06, on a small public release asset of `cli/cli`.

| Request | Result |
| --- | --- |
| `GET` of the `browser_download_url` on `github.com` | 302 to `release-assets.githubusercontent.com`. A `Range` header on this hop also gives 302. |
| `GET` of the asset host URL | 200 with a strong ETag, `accept-ranges: bytes` and the full length. No content encoding. |
| `Range: bytes=1000-` with `If-Range` set to the ETag | 206 with the same ETag and `content-range: bytes 1000-1970/1971`. |
| `Range: bytes=1000-` with another `If-Range` value | 206 with the range. The asset host does not apply `If-Range`. |
| `Range` that starts at the length | 416 with `content-range: bytes */1971`. |

The asset host ignores `If-Range`. Thus Kynex compares the ETag of each 206 answer with the stored ETag. When they differ, Kynex starts again from byte 0. The SHA-256 check stays the last guard. `FakeGitHub` in the tests uses the redirect, the ETag and the range answers of this check.

## Captures

The App tests write frame captures to `tests/Kynex.App.Tests/bin/Release/net11.0/captures`. The agent looked at each capture. These are copies of some of them.

![Home with the update banner, 320 dp](update-download/Home-UpdateBanner-320-100.png)

![The update screen with a release offered, 320 dp](update-download/Update-available-320x640-100.png)

![The update screen during the download, 320 dp, 200% text](update-download/Update-downloading-320x640-200.png)

![The update screen after an interruption, 320 dp](update-download/Update-interrupted-320x640-100.png)

![The update screen with a verified APK, 320 dp](update-download/Update-ready-320x640-100.png)

![The update screen after a failed download, 320 dp](update-download/Update-failed-320x640-100.png)

## Device checks

Not run. A later run must check these on Android 16 or later, with a synthetic signed release:

1. Tap Download. The job notification shows the progress. Workouts stay usable.
2. Turn off the network during the download, then turn it on. The download resumes from the partial file.
3. Stop the app in the Task Manager. Android ends the process with no callback. Open the app. The screen says to tap Download, the partial file stays, and the log has `UpdateTransferRecovered` with `StoppedByUser`. Tap Download. The download resumes.
4. End the process during the download, then open the app. Kynex resumes the partial file in a job.
5. Turn on the notification. Android asks for the notification permission. A new version posts it once, and a tap opens the update screen.
6. Start a workout, then tap Download, then tap Cancel download in the job notification. The download stops and its partial file goes. The workout goes on recording.
7. Restart the device during the download, then open the app. Kynex schedules the job again and resumes the partial file.

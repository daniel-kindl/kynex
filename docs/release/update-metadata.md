# Update metadata

This document is for the release operator. Kynex finds an update in the public GitHub Releases of `daniel-kindl/kynex`. Kynex offers a release only when its signed manifest and the signed revocation ledger pass every check. This document gives the formats and the owner steps. Issue #20 added the check and issue #21 added the download. The decisions are in the [plan of issue #20](https://github.com/daniel-kindl/kynex/issues/20#issuecomment-7447070785) and the [plan of issue #21](https://github.com/daniel-kindl/kynex/issues/21#issuecomment-7448944247).

> [!IMPORTANT]
> Since 2026-12-07, `UpdateTrust.Production` pins the production metadata key and the APK certificate. An installed app trusts only the pins that it was built with. So a new key needs a new app release, and the users must install that release before the new key signs anything.

On 2026-12-09 the owner decided to move the metadata key into CI. The key is the secret `KYNEX_METADATA_KEY` of the protected environments `release` and `release-dryrun`. The `sign` job of the [release workflow](release-workflow.md) signs the manifest and the revocation ledger after the owner approves the environment. Keep an encrypted offline backup of the key, because the secret cannot be read back.

## What Kynex checks

1. Kynex lists the releases with an unauthenticated GET request. It ignores drafts, pre-releases and releases with a tag that is not `v` plus a stable version.
2. A release must have exactly one `.apk` asset, and exactly one of each metadata asset: `kynex-manifest.json`, `kynex-manifest.json.sig` and `kynex-revocations.json`. Each asset must have the state `uploaded`.
3. Kynex reads the live revocation ledger from `release/kynex-revocations.json` on `main`. When that file does not exist, Kynex reads the `kynex-revocations.json` asset of the newest stable release. With no authentic ledger, Kynex offers no release.
4. Kynex reads the manifest of each newer release, newest first, at most five in one check. It skips a release that the ledger revokes.
5. Kynex offers the newest release that passes each check in the list below.

The checks of a release:

- The manifest signature is valid for the pinned key.
- The repository, the app ID and the APK signing certificate are the pinned values.
- The APK name, size and SHA-256 match the release asset.
- The version and the version code are higher than the installed app.
- The device supports the minimum SDK and one of the ABIs.

## Download

Kynex downloads the APK only when the user taps Download on the update screen. A scheduled or manual check never downloads.

1. Kynex stores the consent for the manifest digest of the release that the user saw. Then it asks Android for a user-initiated data transfer job.
2. The job runs a manual check. The check must complete and offer the same manifest digest. The revocation ledger must be fresh and not cached. Otherwise Kynex refuses the download and the user must tap Download again.
3. Kynex reads the APK from the release download URL on `github.com` with no token. It follows the redirect to the asset host. It resumes a partial download only with a strong ETag, with `Range` and `If-Range`. It appends only to a 206 answer with the expected `Content-Range` and the same ETag. Any other answer starts again from byte 0.
4. Kynex keeps the APK only when its size and SHA-256 match the manifest. It never writes past the size in the manifest.
5. The job notification has Cancel download. It cancels only the download. A process can end with no callback, for example at a restart of the device. Then the next app start schedules the job again. The user can end the app in the Task Manager, with a force stop or with a swipe from Recents. If no job waits after that, the next app start keeps the partial file and clears the consent. No later start resumes it. The user taps Download to resume it.

The release notes are the `body` of the GitHub release. They are not signed, and Kynex shows them as plain text, at most 8000 characters. Write them for the users.

Kynex keeps at most one pending APK. Kynex removes it in these cases:

- A ledger revokes its version or its hash.
- A fresh check offers another release.
- The installed version code reaches it.

## Install

Kynex installs the pending APK only when the user taps Install update. Android then asks the user to confirm. Kynex never installs silently and never installs an older version. Before the handoff, Kynex checks in this order:

1. No workout is active or paused. During a workout, the screen shows why Install update waits.
2. A manual check gets a fresh ledger online and offers the manifest digest of the pending APK. Kynex deletes a revoked release.
3. The file still has the size and the SHA-256 of the manifest. A changed file is deleted.
4. The application ID, version name, version code and min SDK of the APK are the values of the manifest.
5. The APK has exactly one signer, the certificate of the manifest. Kynex deletes an APK that does not agree.
6. The free space is at least the APK, plus two times the store and its write-ahead log, plus 64 MiB.
7. Android allows Kynex to install apps. If not, the screen opens the Android setting for Kynex.
8. No workout opened during the checks. Kynex checks this again before Android asks the user to confirm.

The next start needs the free space of step 6 for the recovery copy. Thus a release must agree with its manifest in each of these values. Android itself also refuses an APK with another signer than the installed app.

## Recovery copy

Before the first schema step, the first start of a new version copies the workout store to `recovery/pre-migration.db`. The file is in the no-backup folder. Kynex checks the copy: the SQLite integrity check, the schema version, the tables and the row count of each table. A marker file stays until the last schema step completes. While the store is below the version in the marker, a later start keeps the copy. When a step fails, the app shows the recovery screen, where the user can save the copy to a file. Kynex never deletes the store or the copy there. Do not tell a user to uninstall Kynex, because that deletes the store.

## Canonical JSON

The manifest and the ledger are canonical JSON. Kynex refuses any other form.

- UTF-8 with no byte order mark, and no whitespace outside strings.
- Object keys in ordinal order, with no duplicate key.
- Integers only, with no sign `+`, no leading zero, no fraction and no exponent.
- Strings of printable ASCII with no `"` and no `\`.
- No final newline.

`jq -cSj .` writes this form. Keep all text ASCII.

## Manifest

The asset `kynex-manifest.json` holds the manifest. The asset `kynex-manifest.json.sig` holds the raw 64-byte Ed25519 signature of the exact manifest bytes. The limit of the manifest is 64 KiB.

| Key | Value |
| --- | --- |
| `abis` | The ABIs of the APK. Each one is `arm64-v8a`, `armeabi-v7a`, `x86` or `x86_64`. |
| `apk` | An object with `name` (the APK asset name, ends in `.apk`), `sha256` (64 lowercase hex characters) and `size` (bytes, at most 512 MiB). |
| `applicationId` | `dev.danielkindl.kynex`. |
| `minSdk` | The minimum SDK of the APK, 36 or higher. |
| `repository` | `daniel-kindl/kynex`. |
| `schemaVersion` | `1`. |
| `sequence` | A number that goes up with each manifest, 1 or higher. A higher version must have a higher sequence. |
| `signingCertificateSha256` | The SHA-256 of the APK signing certificate, 64 lowercase hex characters. |
| `tag` | `v` plus `version`. |
| `version` | The stable version, for example `1.2.0`. |
| `versionCode` | The Android version code. |

Do not reuse a sequence for other bytes. Kynex keeps the highest trusted sequence. A manifest with the same version and a lower sequence is a replay. A manifest with the same version and other bytes is a conflict. Kynex refuses both.

## Revocation ledger

The ledger file is an envelope: `{"ledger":"<base64>","signature":"<base64>"}`. The `ledger` value is the base64 of the canonical ledger bytes. The `signature` value is the base64 of the raw 64-byte Ed25519 signature of those bytes. The envelope is canonical JSON too. The limit is 64 KiB.

| Key | Value |
| --- | --- |
| `apkSha256` | The SHA-256 of each revoked APK, 64 lowercase hex characters. |
| `issuedAt` | The time of the signature in Unix seconds. |
| `repository` | `daniel-kindl/kynex`. |
| `schemaVersion` | `1`. |
| `sequence` | A number that goes up with each ledger, 1 or higher. |
| `versions` | Each revoked stable version. |

A ledger is fresh only when all of these are true:

- Kynex read it online in this check.
- It is at most 30 days old.
- Its `issuedAt` is at most 1 day in the future.

Kynex applies the revocations of a stale ledger too, but reports the state as stale. A missing, replayed or conflicting ledger makes Kynex offer no release. Offline, Kynex shows the last verified candidate only when a stored ledger still verifies.

Each release signs a new live ledger. See [revocation source](#revocation-source) for the 30-day limit.

## Owner steps

### Create the metadata key

Do these steps on an offline computer. Never commit the private key, and never put it in an issue, a log or a chat.

```bash
openssl genpkey -algorithm ed25519 -out kynex-metadata.key
openssl pkey -in kynex-metadata.key -pubout -outform DER | tail -c 32 | base64
```

The second command gives the base64 of the 32-byte public key. The key file is PEM in PKCS#8 form. Put its full text in the secret `KYNEX_METADATA_KEY` of the environment `release`. Then make an encrypted offline backup, as for the [APK signing key](release-workflow.md#make-the-encrypted-offline-backup): `gpg --symmetric --cipher-algo AES256 --output kynex-metadata.key.gpg kynex-metadata.key`. Put the copies on two offline media, then delete the plain key file.

### Pin the key and the certificate

1. Get the SHA-256 of the APK signing certificate: `apksigner verify --print-certs kynex.apk`. Write it as 64 lowercase hex characters with no colons.
2. In `src/Kynex.Core/Updates/UpdateTrust.cs`, put the public key bytes and the certificate SHA-256 in `UpdateTrust.Production`.
3. Merge the change through a reviewed pull request. A new key needs a new app release, because each installed app trusts only its pinned key.

### How the sign job signs

The [release workflow](release-workflow.md) does these steps for each release. The release tool writes the canonical JSON, and openssl only makes the signatures.

1. `Kynex.ReleaseTool manifest` writes the manifest source. `jq -cSj .` writes it as `kynex-manifest.json`.
2. `Kynex.ReleaseTool ledger` reads `release/revocations.json` and the live ledger `release/kynex-revocations.json`. It verifies the live ledger with the pins. Then it writes the new canonical ledger bytes with the next sequence and `issuedAt` now.
3. The job writes the key from the secret to a temporary file with mode 0600, and a `trap` removes it. `openssl pkeyutl -sign -rawin` signs the manifest and the ledger bytes.
4. `Kynex.ReleaseTool envelope` writes the envelope `kynex-revocations.json` with no final newline. It refuses a signature that does not verify with the pins.
5. `Kynex.ReleaseTool check` checks the four assets with the release notes.

### Revocation source

`release/revocations.json` is the reviewed, unsigned source of the ledger. Only a reviewed pull request changes it.

```json
{
  "apkSha256": [],
  "versions": []
}
```

It has exactly these two keys. `versions` has each revoked stable version, and `apkSha256` the SHA-256 of each revoked APK, in 64 lowercase hex characters. A list has no duplicate. The release tool refuses another form.

Each release signs a new ledger with this content:

- `sequence` is the sequence of the live ledger plus 1. When `release/kynex-revocations.json` does not exist, it is 1. The tool trusts the live sequence only when its signature verifies with the pins. Otherwise the release stops.
- `issuedAt` is the time of the run.
- A dry run does not read the live ledger, because the dry-run key cannot verify it. Its ledger has sequence 1.

The push step of the `sign` job writes the same envelope bytes to `release/kynex-revocations.json` in the release commit. So the live ledger and the ledger asset of the newest release are the same.

> [!WARNING]
> A ledger is stale 30 days after its `issuedAt`, and each device then reports the revocation state as stale. Each release signs a new ledger. When no release comes for 30 days, the ledger must be signed again. A scheduled workflow that signs a fresh ledger with the same content is a follow-up. Until it exists, make a patch release, or sign a ledger by hand (see below), at least every 30 days.

### Revoke a release

1. Add the version to `versions` in `release/revocations.json`. To revoke only one APK of a version, add its SHA-256 to `apkSha256`. Add the version too, unless other APKs of that version stay safe. The installed-release warning uses the APK hash only when the app knows the hash of its own APK.
2. Merge the change through a reviewed pull request.
3. Make a release. Its ledger has the revocation. If no new version is ready, sign a ledger by hand (see below).
4. Kynex warns about a revoked installed release, but never removes it.

### Sign a ledger by hand

Use this only when no release can sign the ledger, for example for a revocation with no new version. Use the offline copy of the key.

```bash
dotnet run --project tools/Kynex.ReleaseTool --configuration Release -- ledger \
  --revocations release/revocations.json --previous release/kynex-revocations.json --out ledger.json
openssl pkeyutl -sign -inkey kynex-metadata.key -rawin -in ledger.json -out ledger.sig
dotnet run --project tools/Kynex.ReleaseTool --configuration Release -- envelope \
  --ledger ledger.json --signature ledger.sig --out release/kynex-revocations.json
```

Open a pull request with the new `release/kynex-revocations.json`, and merge it after review. Kynex reads it with the GitHub contents API at the next check.

Do not delete the live file. Without it, Kynex reads the ledger asset of the newest release. That ledger can have a lower sequence than the trusted one, so Kynex refuses it and offers no release.

## Update state

Kynex keeps the update state in its own SQLite file, apart from the workout store. The file has the trusted sequences, the trusted ledger, the conditional request caches, the last verified candidate with its release notes, and the retry schedule. It has no workout data. A backup must not include this file, because a restore could bring back lower trusted sequences. Issue #19 adds backup.

The download files and the update preferences are in the no-backup app files folder. The download files are the download record, the partial file and the pending APK. The preferences are the dismissed version, the notification choice and the consent. They have no workout data.

## Limits

- The check uses no token. GitHub allows 60 unauthenticated requests per hour for each address, and a 304 answer counts too.
- A scheduled check runs at most once per 24 hours. After a failure, the next attempt waits 15 minutes, then twice as long each time, at most 24 hours. After a rate limit, Kynex waits until GitHub allows requests again, at least 1 minute and at most 24 hours. Kynex ignores a stored wait more than 24 hours ahead, because only a clock change can cause it. A manual check skips the 24 hours and the backoff, but not a rate limit.
- Kynex reads at most three pages of 100 releases, and at most 2 MiB for each page.
- A download job makes at most 5 attempts after offline, 429 and 5xx failures. The delay starts at 2 seconds and doubles, at most 1 minute, with jitter. Kynex waits for `Retry-After` up to 15 minutes. A longer wait stops the run. Another 4xx answer, an invalid answer, or a size or hash mismatch does not retry.
- Before each attempt, the free space must be at least the remaining bytes plus 64 MiB.
- A partial download older than 7 days expires, and the user must tap Download again. A pending APK does not expire.
- The asset host answers a range request with 206 also when `If-Range` does not match. Kynex compares the ETag of the 206 answer with the stored ETag, and the SHA-256 check stays the last guard.

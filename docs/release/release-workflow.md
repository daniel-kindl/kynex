# Release workflow

This page tells the owner how to set up and run the release workflow, [release.yml](../../.github/workflows/release.yml), and how to keep the APK signing key safe. The signed formats and the owner steps for the metadata are in [update metadata](update-metadata.md).

Only the owner starts a release, approves the signing and publishes the release. The workflow never publishes a release and never creates a tag.

## Trust rules

- Pull request builds and ordinary builds have no secret. Only the `sign` job of `release.yml` reads a secret.
- The `sign` job uses a protected environment, so it waits for the owner's approval before it signs.
- The `sign` job needs the Verify checks, the version check and the APK build. If one of them fails, nothing is signed.
- CI never has the metadata key. The owner signs the manifest and the ledger offline.
- Each job runs only on `main`, and no job condition uses a status function such as `always()`. The default permissions are `contents: read`.
- A run step never expands an input. The inputs go through environment variables.

The repository check `node scripts/check-release-workflow.mjs` keeps these rules. CI runs it with its tests.

## One-time setup

Do these steps once in the repository settings. The agent does not change settings.

### Create the APK signing key

Do this on an offline computer. Never commit the keystore, and never put it in an issue, a log or a chat.

```bash
keytool -genkeypair -keystore kynex-release.keystore -storetype PKCS12 -alias kynex \
  -keyalg RSA -keysize 4096 -validity 10000 -dname "CN=Kynex, O=Daniel Kindl"
keytool -list -v -keystore kynex-release.keystore -alias kynex | grep SHA256:
```

The second command gives the SHA-256 of the certificate. Write it as 64 lowercase hex characters with no colons. Kynex keeps this key for each release. A new key needs a new app ID, because Android refuses an update with another signer.

### Make the encrypted offline backup

1. Encrypt the keystore with a long passphrase: `gpg --symmetric --cipher-algo AES256 --output kynex-release.keystore.gpg kynex-release.keystore`.
2. Put copies of `kynex-release.keystore.gpg` on two offline media, in two places.
3. Keep the passphrase and the keystore password apart from the media, for example in a password manager.
4. Do the restore check below now, and then once each year.

### Pin the certificate and the metadata key

Follow [pin the key and the certificate](update-metadata.md#pin-the-key-and-the-certificate). The release tool reads the pins from `UpdateTrust.Production`. Until they are pinned, the workflow refuses each release.

### Current setup

On 2026-12-07 the owner had the agent do these steps:

- The agent created the APK signing key with the commands above, and the Ed25519 metadata key with Node.js crypto in the same PKCS#8 format. It created them on the owner's workstation, not on an offline computer. Both private keys and the keystore password are in a folder that only the owner's user can read.
- `UpdateTrust.Production` pins the metadata public key and the certificate SHA-256 `064aeaf5f5719d907b9b2c6e61ae1cfdb2a176a5f4f0dd211dca1db6e4c2becd`.
- The environment `release` exists. Its required reviewer is the owner, it allows only `main`, and administrators cannot bypass it. It has the four secrets below.
- The environment `release-dryrun` exists with the same rules. Its secrets come from a throwaway test keystore. The repository variables `KYNEX_DRYRUN_METADATA_PUBLIC_KEY` and `KYNEX_DRYRUN_CERTIFICATE_SHA256` hold the public test pins. The private test keys were kept only in a temporary folder of the agent. So a later dry run can need new test keys, new secrets and new variables.

A dry run of version 0.0.1 passed on 2026-12-07. The [build run](https://github.com/daniel-kindl/kynex/actions/runs/47928569007) signed the APK with the test key after the owner's approval and made the draft. The agent then signed the manifest and a ledger with the test metadata key and uploaded them. The [check run](https://github.com/daniel-kindl/kynex/actions/runs/47930469437) gave "passed: the draft release is complete". The agent deleted the draft, and no tag was made. An [earlier run](https://github.com/daniel-kindl/kynex/actions/runs/47908812067) failed, because the tool did not read the signer lines of apksigner 37. Pull request #83 fixed it.

These owner steps are still open: the encrypted offline backup of both production keys, and the bypass for the release tag.

### Create the environments

In Settings, Environments, create the environment `release`:

1. Required reviewers: the owner. Turn on "Prevent self-review" only if another reviewer exists.
2. Deployment branches and tags: "Selected branches and tags", with only `main`.
3. Turn off "Allow administrators to bypass configured protection rules".
4. Environment secrets:

| Secret | Value |
| --- | --- |
| `KYNEX_APK_KEYSTORE_BASE64` | The output of `base64 -w0 kynex-release.keystore`. |
| `KYNEX_APK_KEYSTORE_PASSWORD` | The keystore password. |
| `KYNEX_APK_KEY_ALIAS` | `kynex`. |
| `KYNEX_APK_KEY_PASSWORD` | The key password. For a PKCS12 keystore, it is the keystore password. |

For a dry run, create the environment `release-dryrun` with the same protection rules. Give it the same secrets, but from a throwaway test keystore. Then set two repository variables with the test pins: `KYNEX_DRYRUN_METADATA_PUBLIC_KEY` (base64) and `KYNEX_DRYRUN_CERTIFICATE_SHA256` (lowercase hex). Never put a production value in the dry-run environment. A dry run does not compare its version with the last release, because the dry-run key cannot verify a production manifest.

### Allow the release tag

The ruleset "Restrict release tag creation" blocks each `v*` tag. A published release creates its tag, so the owner must add a bypass for the owner, or change the ruleset for the publish. Do this in the repository settings when you publish the first release.

## Make a release

1. Merge each change for the release to `main`. The `Verify` check must pass.
2. In Actions, Release, Run workflow on `main`. Set mode `build`, the version (for example `1.2.0`) and a version code that is higher than the last release.
3. The workflow runs the Verify checks, checks the version, and builds the APK. Then the `sign` job waits. Read the run, then approve the deployment to `release`.
4. The `sign` job signs the APK and creates the draft release `v<version>` with `kynex-<version>.apk` and `manifest-source.json`. The job summary gives the APK SHA-256 and the certificate SHA-256. The certificate must be the pinned certificate.
5. On the offline computer, download `manifest-source.json`, check it, and [sign the manifest](update-metadata.md#sign-a-manifest). Use the current signed ledger from `release/kynex-revocations.json` on `main`.
6. Upload `kynex-manifest.json`, `kynex-manifest.json.sig` and `kynex-revocations.json` to the draft. Delete `manifest-source.json` from the draft. Write the release notes in the draft.
7. Run the workflow again with mode `check` and the same version. It must pass.
8. Publish the draft. Do not change its assets after that. A correction is a new version, and a bad release gets a revocation.

If a step fails, delete the draft and start again with the same version. A published release is never replaced.

## Check the key recovery

Do this check on an offline computer once each year, and after each change of the media.

```bash
gpg --decrypt --output restored.keystore kynex-release.keystore.gpg
keytool -list -v -keystore restored.keystore -alias kynex | grep SHA256:
shred -u restored.keystore
```

The SHA-256 must be the pinned certificate. If a copy does not decrypt, make a new copy from a copy that does.

To test the full path with throwaway keys and no network, run `scripts/release-dry-run.sh <release APK>`. It signs the APK, writes and signs the metadata, checks the draft and refuses changed drafts. It also makes and restores an encrypted backup of the test key. It deletes the test keys at the end.

# Release workflow

This page tells the owner how to set up and run the release workflow, [release.yml](../../.github/workflows/release.yml), and how to keep the signing keys safe. The signed formats are in [update metadata](update-metadata.md).

Only the owner starts a release and approves the signing. On 2026-12-09 the owner decided to use a one-button release, as in Folium. One run prepares the version, builds the APK, and signs the APK, the manifest and a new revocation ledger. Then it pushes one `chore(release): X.Y.Z` commit and the `vX.Y.Z` tag to `main` with a deploy key, and publishes the release. The run needs one approval. On the same day the owner decided to move the Ed25519 metadata key into CI. It is the secret `KYNEX_METADATA_KEY` of the protected environments. Before that, the owner signed the metadata offline.

## Trust rules

- Pull request builds and ordinary builds have no secret. Only the `sign` job of `release.yml` reads a secret.
- The `sign` job uses a protected environment, so it waits for the owner's approval before it signs. It reads the APK signing secrets, `KYNEX_METADATA_KEY` and the deploy key `KYNEX_RELEASE_DEPLOY_KEY`, and no other secret.
- The `sign` job needs the Verify checks, the `prepare` job and the APK build. If one of them fails, nothing is signed.
- The `sign` job writes the metadata key and the deploy key to temporary files with mode 0600. A `trap` removes each file at the end of its step.
- Only the `sign` job can push, and only in the push step, which does not run in a dry run. Only that step reads the deploy key. It pushes over SSH to `git@github.com`. It checks the host key against the pinned ed25519 key of `github.com`. Each `StrictHostKeyChecking` option in a workflow must be `yes`. No job force-pushes or forces a tag.
- The `sign` job keeps the read-only token. The push uses the deploy key, not the `GITHUB_TOKEN`.
- Only the `release` job can write. It needs the `sign` job, never runs in a dry run and never pushes. It creates the release with `--verify-tag` from the tag that `sign` pushed. It publishes a stable release, not a draft and not a pre-release.
- Each job runs only on `main`, and no job condition uses a status function such as `always()`. The default permissions are `contents: read`.
- A run step never expands an input. The inputs go through environment variables.

The repository check `node scripts/check-release-workflow.mjs` keeps these rules. CI runs it with its tests.

## Jobs

| Job | Secret | What it does |
| --- | --- | --- |
| `verify` | None | Runs the reusable Verify workflow on the commit to release. |
| `prepare` | None | Runs `Kynex.ReleaseTool prepare`, checks the version against the last release with `next`, and keeps the changed files as an artifact. |
| `build` | None | Builds the universal APK with the new version and version code. A throwaway debug key signs it. |
| `sign` | APK key, metadata key, deploy key | Signs the APK, writes and signs the manifest, signs a new revocation ledger, runs `check` on the four assets and keeps them as an artifact. Not in a dry run, it then commits the changed files, tags the commit, and pushes both with `git push --atomic` and the deploy key. |
| `release` | None | Publishes the release from the pushed tag with the four assets. It uses the `GITHUB_TOKEN` with `contents: write`. |

### Version rules

`prepare` reads the conventional commit titles since the latest `vX.Y.Z` tag that `main` contains. With no tag, it reads each commit and starts from `ApplicationDisplayVersion` in `src/Kynex.Android/Kynex.Android.csproj`.

- `auto`: a breaking change (`type!:` or a `BREAKING CHANGE:` footer) raises the major part. A `feat` raises the minor part, and each other commit raises the patch part. While the major part is 0, a breaking change raises only the minor part, as in Folium.
- `patch`, `minor` and `major` set the bump.
- The version code is major * 10000 + minor * 100 + patch, for example 1.2.3 gives 10203. So a higher version always has a higher version code. The minor and patch parts are at most 99.
- The tool refuses a release with no commit since the tag, or with an empty Unreleased section in `CHANGELOG.md`. It also refuses a tag that exists, and a version code that is not higher than `ApplicationVersion`.

The tool writes the new `ApplicationDisplayVersion` and `ApplicationVersion`, and moves the Unreleased entries under a new `## X.Y.Z` heading. These entries are also the release notes. Kynex shows at most 8000 characters of the notes.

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
- The environment `release` exists. Its required reviewer is the owner, it allows only `main`, and administrators cannot bypass it. It has the six secrets below.
- The environment `release-dryrun` exists with the same rules. Its secrets come from a throwaway test keystore. The repository variables `KYNEX_DRYRUN_METADATA_PUBLIC_KEY` and `KYNEX_DRYRUN_CERTIFICATE_SHA256` hold the public test pins. The private test keys were kept only in a temporary folder of the agent. So a later dry run can need new test keys, new secrets and new variables.

On 2026-12-09 the owner put the metadata key into the secret `KYNEX_METADATA_KEY` of both environments. The test key in `release-dryrun` must agree with `KYNEX_DRYRUN_METADATA_PUBLIC_KEY`. If it does not, the `check` step of a dry run refuses the manifest. Then set the variable again from the test key.

A dry run of version 0.0.1 of the earlier two-step workflow passed on 2026-12-07. The [build run](https://github.com/daniel-kindl/kynex/actions/runs/47928569007) signed the APK with the test key after the owner's approval and made the draft. The agent then signed the manifest and a ledger with the test metadata key and uploaded them. The [check run](https://github.com/daniel-kindl/kynex/actions/runs/47930469437) gave "passed: the draft release is complete". The agent deleted the draft, and no tag was made. An [earlier run](https://github.com/daniel-kindl/kynex/actions/runs/47908812067) failed, because the tool did not read the signer lines of apksigner 37. Pull request #83 fixed it.

On 2026-12-09 the agent added the deploy key and the ruleset bypasses, with the owner's OK (see [allow the release push](#allow-the-release-push)).

This owner step is still open: the encrypted offline backup of both production keys.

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
| `KYNEX_METADATA_KEY` | The Ed25519 metadata private key, PEM in PKCS#8 form, the full text of `kynex-metadata.key`. |
| `KYNEX_RELEASE_DEPLOY_KEY` | The private key of the write deploy key, in OpenSSH form. Only in `release`. |

For a dry run, create the environment `release-dryrun` with the same protection rules. Give it the same secrets, but from a throwaway test keystore and a throwaway test metadata key. Do not give it `KYNEX_RELEASE_DEPLOY_KEY`, because a dry run never pushes. Then set two repository variables with the test pins: `KYNEX_DRYRUN_METADATA_PUBLIC_KEY` (base64) and `KYNEX_DRYRUN_CERTIFICATE_SHA256` (lowercase hex). Never put a production value in the dry-run environment. The dry-run key cannot verify the production manifest and ledger. So a dry run does not compare its version with the last release, and its ledger starts at sequence 1.

### Allow the release push

The `sign` job pushes the `chore(release): X.Y.Z` commit to `main` and the `vX.Y.Z` tag with a write deploy key. The `GITHUB_TOKEN` cannot push them, because the repository rulesets of `main` need a pull request and the `Verify` check. GitHub does not allow GitHub Actions as a bypass actor in a personal repository.

The setup:

- A write deploy key in Settings, Deploy keys. Its private key is the secret `KYNEX_RELEASE_DEPLOY_KEY`, only in the environment `release`.
- The rulesets "Require PR on main" and "Restrict release tag creation" let deploy keys bypass them.
- The ruleset "Protect main" (no force push, no deletion, linear history) has no bypass. So the deploy key cannot force-push or delete `main`.

The push is in the `sign` job, after the approval. A second job with the protected environment would need a second approval.

A deploy key can push to each branch and tag that a ruleset does not block. Keep the private key only in the secret. To replace it, add a new deploy key, set the secret again, and then remove the old deploy key.

The push of the release commit starts the `CI` workflow on `main`, so the `Verify` checks run on the release commit too. The release does not wait for that run.

The workflow pins the ed25519 host key of `github.com`. If GitHub changes its host key, the push fails with a host key error and changes nothing. Then copy the new key from the [GitHub SSH key fingerprints](https://docs.github.com/en/authentication/keeping-your-account-and-data-secure/githubs-ssh-key-fingerprints) page into `GITHUB_HOST_KEY` in `release.yml`.

## Make a release

1. Merge each change for the release to `main`. Each change adds its line under "## Unreleased" in `CHANGELOG.md`. The `Verify` check must pass.
2. Optional: in Actions, Release, Run workflow on `main` with `dry_run` on. Approve the deployment to `release-dryrun`. The run stops after `sign` and keeps the four assets as the artifact `release-assets`. It never pushes, never tags and never publishes.
3. In Actions, Release, Run workflow on `main`. Select the bump, normally `auto`, and leave `dry_run` off.
4. The workflow runs the Verify checks, prepares the version and builds the APK. The `prepare` log gives the version and the version code. Then the `sign` job waits. Read the run, then approve the deployment to `release`.
5. The `sign` job signs the APK, the manifest and the ledger, and checks the four assets. The job summary gives the APK SHA-256 and the certificate SHA-256. The certificate must be the pinned certificate.
6. The `sign` job pushes the release commit and the tag. Then the `release` job publishes `vX.Y.Z` with `kynex-X.Y.Z.apk`, `kynex-manifest.json`, `kynex-manifest.json.sig` and `kynex-revocations.json`. The release commit also writes the same ledger to `release/kynex-revocations.json`, which is the live ledger.

Do not change the assets after the release. A correction is a new version, and a bad release gets a revocation.

### When a run fails

- Before the push step of `sign`, nothing changed on GitHub. Fix the cause and start a new run.
- If `main` moved after `prepare`, the push step stops before it pushes. Start a new run.
- The push is atomic, so the commit and the tag are both on GitHub or both not.
- If the `release` job fails after the push, re-run that job from the run page. It reads only the artifacts of the run, so it needs no new approval. Do not start a new run: `prepare` would compute the next version from the new tag.
- If the re-run fails again, download the artifacts `release-assets` and `release-meta` of the run. Then create the release by hand with the four assets and the notes: `gh release create vX.Y.Z --verify-tag --title "Kynex X.Y.Z" --notes-file release-notes.md` and the four files. The artifacts stay for 7 days.

## Check the key recovery

Do this check on an offline computer once each year, and after each change of the media.

```bash
gpg --decrypt --output restored.keystore kynex-release.keystore.gpg
keytool -list -v -keystore restored.keystore -alias kynex | grep SHA256:
shred -u restored.keystore
```

The SHA-256 must be the pinned certificate. If a copy does not decrypt, make a new copy from a copy that does.

Do the same check for the backup of the metadata key `kynex-metadata.key`. Decrypt it, and compare its public key with the pin (see [create the metadata key](update-metadata.md#create-the-metadata-key)). The secret in GitHub cannot be read back, so the offline backup is the only copy that the owner can restore.

To test the `prepare` and `sign` jobs with throwaway keys and no network, run `scripts/release-dry-run.sh <release APK>`. The APK must have the version that `prepare` gives. The script runs `prepare` and `next`, and signs the APK. It writes and signs the manifest and the ledger, writes the ledger envelope, and checks the four assets. It also checks sequence 2 of the next release, and refuses bad assets and bad signatures. It makes and restores an encrypted backup of the test key. It deletes the test keys at the end. It does not run the `build` job, the push or the `release` job.

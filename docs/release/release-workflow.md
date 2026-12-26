# Release workflow

This page tells the owner how to set up and run the release workflow, [release.yml](../../.github/workflows/release.yml), and how to keep the APK signing key safe.

Only the owner starts a release and approves the signing. One run prepares the version, builds the APK and signs it. Then it pushes one `chore(release): X.Y.Z` commit and the `vX.Y.Z` tag to `main` with a deploy key. It publishes the release with one asset, the signed APK `kynex-X.Y.Z.apk`. The run needs one approval. The in-app updater offers a release only with the tag `vX.Y.Z` and exactly one asset `kynex-X.Y.Z.apk`. It skips a draft or a pre-release. So keep that tag and asset name. Android accepts the update only when the signing certificate is the same.

## Trust rules

- Pull request builds and ordinary builds have no secret. Only the `sign` job of `release.yml` reads a secret.
- The `sign` job uses a protected environment, so it waits for the owner's approval before it signs. It reads the APK signing secrets and the deploy key `KYNEX_RELEASE_DEPLOY_KEY`, and no other secret.
- The deploy job of `website.yml` uses the environment `github-pages`, because GitHub Pages needs it. That environment has no secret and allows only `main`. No other job can use an environment.
- The `sign` job needs the Verify checks, the `prepare` job and the APK build. If one of them fails, nothing is signed.
- The `sign` job writes the keystore and the deploy key to temporary files with mode 0600. A `trap` removes each file at the end of its step.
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
| `prepare` | None | Runs `Kynex.ReleaseTool prepare`, checks that no release of the version exists, and keeps the changed files as an artifact. |
| `build` | None | Builds the universal APK with the new version and version code. A throwaway debug key signs it. |
| `sign` | APK key, deploy key | Signs the APK, runs `check` on it and keeps it as an artifact. Not in a dry run, it then commits the changed files, tags the commit, and pushes both with `git push --atomic` and the deploy key. |
| `release` | None | Publishes the release from the pushed tag with the APK. It uses the `GITHUB_TOKEN` with `contents: write`. |

`check` refuses the release unless these hold:

- The folder has exactly one APK, named `kynex-X.Y.Z.apk`.
- The APK has one signer, with the pinned certificate.
- The package, the version name, the version code and the ABIs (`arm64-v8a` and `x86_64`) are right.
- The release has notes.

### Version rules

`prepare` reads the conventional commit titles since the latest `vX.Y.Z` tag that `main` contains. With no tag, it reads each commit and starts from `ApplicationDisplayVersion` in `src/Kynex.Android/Kynex.Android.csproj`.

- `auto`: a breaking change (`type!:` or a `BREAKING CHANGE:` footer) raises the major part. A `feat` raises the minor part, and each other commit raises the patch part. While the major part is 0, a breaking change raises only the minor part, as in Folium.
- `patch`, `minor` and `major` set the bump.
- The version code is major * 10000 + minor * 100 + patch, for example 1.2.3 gives 10203. So a higher version always has a higher version code. The minor and patch parts are at most 99.
- The tool refuses a release with no commit since the tag, or with an empty Unreleased section in `CHANGELOG.md`. It also refuses a tag that exists, and a version code that is not higher than `ApplicationVersion`.

The tool writes the new `ApplicationDisplayVersion` and `ApplicationVersion`, and moves the Unreleased entries under a new `## X.Y.Z` heading. These entries are also the release notes.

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

### Pin the certificate

The release tool reads the pin from `CERTIFICATE_SHA256` in `tools/Kynex.ReleaseTool/ReleaseIdentity.cs`. It is public, not a secret. It is the SHA-256 of the certificate of the production key: `064aeaf5f5719d907b9b2c6e61ae1cfdb2a176a5f4f0dd211dca1db6e4c2becd`. A release signed with another key fails `check`.

### Current setup

- The environment `release` exists. Its required reviewer is the owner, it allows only `main`, and administrators cannot bypass it. It has the secrets below.
- The environment `release-dryrun` exists with the same rules. Its secrets come from a throwaway test keystore. The repository variable `KYNEX_DRYRUN_CERTIFICATE_SHA256` holds the public test pin. So a later dry run can need a new test keystore, new secrets and a new variable.
- The deploy key and the ruleset bypasses exist (see [allow the release push](#allow-the-release-push)).
- No release exists yet, so the push with the deploy key and `gh release create` have not run on GitHub.

This owner step is still open: the encrypted offline backup of the production keystore.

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
| `KYNEX_RELEASE_DEPLOY_KEY` | The private key of the write deploy key, in OpenSSH form. Only in `release`. |

For a dry run, create the environment `release-dryrun` with the same protection rules. Give it the first four secrets, but from a throwaway test keystore. Do not give it `KYNEX_RELEASE_DEPLOY_KEY`, because a dry run never pushes. Then set the repository variable `KYNEX_DRYRUN_CERTIFICATE_SHA256` to the lowercase hex SHA-256 of the test certificate. Never put a production value in the dry-run environment.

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

1. Merge each change for the release to `main`. Each change adds its line under "## Unreleased" in `CHANGELOG.md`. The `Verify` check must pass. Remove each "not yet released" note from `README.md` for a feature in this release.
2. Optional: in Actions, Release, Run workflow on `main` with `dry_run` on. Approve the deployment to `release-dryrun`. The run stops after `sign` and keeps the APK as the artifact `release-assets`. It never pushes, never tags and never publishes.
3. In Actions, Release, Run workflow on `main`. Select the bump, normally `auto`, and leave `dry_run` off.
4. The workflow runs the Verify checks, prepares the version and builds the APK. The `prepare` log gives the version and the version code. Then the `sign` job waits. Read the run, then approve the deployment to `release`.
5. The `sign` job signs the APK and checks it. The job summary gives the APK SHA-256 and the certificate SHA-256. The certificate must be the pinned certificate.
6. The `sign` job pushes the release commit and the tag. Then the `release` job publishes `vX.Y.Z` with `kynex-X.Y.Z.apk`.

Do not change the asset after the release. A correction is a new version.

### When a run fails

- Before the push step of `sign`, nothing changed on GitHub. Fix the cause and start a new run.
- If `main` moved after `prepare`, the push step stops before it pushes. Start a new run.
- The push is atomic, so the commit and the tag are both on GitHub or both not.
- If the `release` job fails after the push, re-run that job from the run page. It reads only the artifacts of the run, so it needs no new approval. Do not start a new run: `prepare` would compute the next version from the new tag.
- If the re-run fails again, download the artifacts `release-assets` and `release-meta` of the run. Then create the release by hand with the APK and the notes: `gh release create vX.Y.Z --verify-tag --title "Kynex X.Y.Z" --notes-file release-notes.md kynex-X.Y.Z.apk`. The artifacts stay for 7 days.

## Check the key recovery

Do this check on an offline computer once each year, and after each change of the media.

```bash
gpg --decrypt --output restored.keystore kynex-release.keystore.gpg
keytool -list -v -keystore restored.keystore -alias kynex | grep SHA256:
shred -u restored.keystore
```

The SHA-256 must be the pinned certificate. If a copy does not decrypt, make a new copy from a copy that does. The secret in GitHub cannot be read back, so the offline backup is the only copy that the owner can restore.

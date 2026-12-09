# Release workflow evidence

This record gives the evidence for issue #23, "Gate stable APK publishing". It covers AC-051 and AC-052 of the Kynex v0.6 specification in issue #5. The decisions are in the [plan of issue #23](https://github.com/daniel-kindl/kynex/issues/23#issuecomment-7475715518). On 2026-12-07 the owner decided that the agent changes no repository setting. On 2026-12-09 the owner allowed the agent to set the keys, secrets, environments and rulesets of the one-button release.

- Date: 2026-12-07.
- Branch: `ci/23-gate-release`.
- Run by: the agent on the owner's workstation.
- Keys: throwaway only. The tests make an Ed25519 key at run time. The dry run makes a throwaway keystore and a throwaway metadata key, and deletes them. No production private key exists in the repository, in a test, in a log or in this record. The repository has only the public pins.

## Summary

| Criterion | Result |
| --- | --- |
| Pull request and ordinary builds cannot read a production key or publish (AC-051) | PASS by the repository check. Only the `sign` job of `release.yml` reads a secret. `verify.yml` and `mutation.yml` have none. No workflow uses `pull_request_target` or `workflow_run`. |
| The protected environment waits for the owner before signing and publishing (AC-051) | PASS by the repository check: the `sign` job uses an environment, and only `sign` reads a secret. On 2026-12-09 the settings were read with the GitHub API: `release` and `release-dryrun` each have the owner as the required reviewer, allow only `main`, and administrators cannot bypass them. The `sign` job of dry run [48394655630](https://github.com/daniel-kindl/kynex/actions/runs/48394655630) waited for the owner in `release-dryrun`. A wait in `release` is NOT RUN until the first release. |
| Each failed required check blocks publication (AC-051) | PASS by the repository check: the `sign` job needs the reusable Verify workflow, `prepare` and `build`, and `release` needs `sign`. In dry run 48394655630, `sign` waited only after Verify, the Android host job, `prepare` and `build` passed. A run with a failing check is NOT RUN. |
| Exactly one universal APK with the manifest, the signature, the ledger and notes (AC-051) | PASS by the tool tests, and by the dry run of the two-step flow on 2026-12-07. The one-button flow (`sign` runs the release tool `check` on the four assets) is NOT RUN on GitHub until dry run 48394655630 finishes. |
| Version monotonicity | PASS by the tool tests (`prepare` refuses a version code that is not higher, `next` compares with the last release), and by the dry run of 2026-12-07. |
| Separate signing identities: CI never has the metadata key (C-013) | Superseded. On 2026-12-09 the owner decided that CI signs the metadata in the protected `release` environment, so the release is one button. This changes C-013 and UPD-001 step 9 of the approved specification. Issue #5 records the decision. See [the release workflow](../release/release-workflow.md). The APK key and the metadata key stay separate keys. The repository check now allows only the secret `KYNEX_METADATA_KEY`, and only in the `sign` job. |
| The pinned APK certificate (AC-052) | PASS by the tool tests and the dry run of 2026-12-07. `UpdateTrust.Production` pins the production certificate since #82. |
| No secret in a log or an artifact (AC-052) | PASS by review: the tool prints only categories. The keystore, the metadata key and the deploy key are written to 0600 files in the runner temp folder, and a trap removes them. The artifacts are `release-meta` (the prepared files), `unsigned-apk` (the debug-signed build, no secret) and `release-assets` (the four assets). A log of a signing run on GitHub is NOT RUN. |
| Encrypted offline key recovery (AC-052) | PASS in the dry run with a throwaway key. The owner's yearly check of the real backup is NOT RUN. |

The repository check reads the workflow text. It does not run the workflow. It refuses the known ways to weaken the rules. Examples are `secrets: inherit`, `toJSON(secrets)` and `secrets['NAME']`, and an environment that can be empty. A job condition with `||` or a status function such as `always()` also fails. The protected environment, its required reviewer and its branch rule are the real gate.

## Update of 2026-12-09: the release push

The one-button workflow first pushed the release commit and the tag from the `release` job with the `GITHUB_TOKEN`. That push cannot pass the rulesets of `main`. GitHub does not allow GitHub Actions as a bypass actor in a personal repository. So the push step of the `sign` job now pushes with the write deploy key `KYNEX_RELEASE_DEPLOY_KEY`. It uses SSH with the pinned ed25519 host key of `github.com`. The step does not run in a dry run. The `release` job only creates the release with `--verify-tag`. See [allow the release push](../release/release-workflow.md#allow-the-release-push).

| Check | Result |
| --- | --- |
| `node scripts/check-release-workflow.mjs` | PASS, 3 workflows |
| `node --test scripts/check-release-workflow.test.mjs`: 83 tests. The new tests cover the push only in the guarded step of `sign`, the deploy key only in that step, the allowed secrets of `sign`, weak host key checking, a push in `release`, `--verify-tag` and a draft on a continuation line. Each new rule test failed before its rule existed. The test of the deploy key in `release` passed at once, because the old secret rule covers it. | PASS |
| The pinned host key gives the published fingerprint `SHA256:+DiY3wvvV6TuJJhbpZisF/zLDA0zPMSvHdkr4UvCOqU` (`ssh-keygen -lf`) | PASS |
| The push with the deploy key and the ruleset bypass on GitHub | NOT RUN. Only a release run can do it. |
| `actionlint` 1.7.12 on the three workflows of `main` at `492b824`, checksum verified, on 2026-12-09 | PASS. Its shellcheck step is NOT RUN, because shellcheck is not installed. |

## Automated checks

This section and the next record the two-step flow of 2026-12-07: a plan job, a draft release, owner steps offline and a check job. The one-button flow replaced it on 2026-12-09.

| Check | Result |
| --- | --- |
| `tests/Kynex.ReleaseTool.Tests`: 53 tests for the aapt2 and apksigner output, the version plan, the manifest source and the draft check | PASS |
| Mutation of three rules (extra asset, revoked release, equal version code) | Each break failed one test. |
| `node scripts/check-release-workflow.mjs` | PASS, 3 workflows |
| `node --test scripts/check-release-workflow.test.mjs`: 28 tests, each breaks one trust rule | PASS |
| `actionlint` 1.7.12 on the three workflows, checksum verified | PASS. Its shellcheck step is NOT RUN, because shellcheck is not installed. |

## Local dry run

This section records the two-step flow of 2026-12-07. The next section records the one-button flow.

`scripts/release-dry-run.sh` ran on a Release build of the Android host, version 0.2.0 and version code 2, with build tools 36.0.0, OpenSSL 4.0.3 and GnuPG. The hashes are replaced with `<sha256>` here.

```text
== 3. Sign job: decode the keystore and sign, as release.yml does
signers: 1, debug signer gone: 0
package: name='dev.danielkindl.kynex' versionCode='2' versionName='0.2.0'
minSdkVersion:'36'
native-code: 'arm64-v8a' 'x86_64'
== 4. Plan job: first release
sequence=1
== 5. Sign job: manifest source
passed: manifest source written
== 6. Owner steps from docs/release/update-metadata.md, offline
manifest source is already canonical
== 7. Check job: the draft as the owner left it
passed: the draft release is complete
== 8. Negative checks
problem: ExtraAsset (left-over manifest source)
problem: NoReleaseNotes (no notes)
problem: ApkMismatch (changed APK)
problem: ManifestInvalid (other pinned certificate)
problem: the production metadata key and APK certificate are not pinned in UpdateTrust.Production
problem: VersionNotHigher (same version again)
problem: VersionCodeNotHigher (same version code again)
sequence=2
== 9. Encrypted offline backup of the signing key, and the restore check
backup is not the plain keystore: yes
restored fingerprint equals the APK certificate: yes
a wrong passphrase does not decrypt: yes
```

The re-signed APK has one signer, so `apksigner` replaced the debug signature of the build. The owner commands of [update metadata](../release/update-metadata.md) made a manifest that the tool accepted. The manifest source is already in the canonical form, so `jq -cSj .` does not change it.

## Local dry run of the one-button flow (2026-12-09)

`scripts/release-dry-run.sh` now runs the commands of the `prepare` and `sign` jobs of the one-button `release.yml`. It keeps the order and the arguments of a dry run. It runs `prepare` and `next`, signs the APK and writes the manifest source. It writes the ledger from `release/revocations.json`. It signs the manifest and the ledger with `openssl pkeyutl -sign -rawin`. Then it writes the ledger envelope, and runs `check` on the four assets with the notes from `prepare`. It does not run the `build` job, the push step or the `release` job. It uses throwaway keys and no network, and it writes only into its work folder.

- APK: a fresh Release build of the Android host at `6f59f7a` with `--no-incremental`, `dev.danielkindl.kynex-Signed.apk`. `aapt2 dump badging` gives the package `dev.danielkindl.kynex`, versionCode 200, versionName 0.2.0 and minSdk 36. On this commit, `prepare --bump auto` gives the same version and version code.
- Tools: OpenSSL 4.0.3 of the host, GnuPG 2.4.9, Android build tools 36.0.0, and the .NET SDK in `global.json`. The container has no openssl, so `OPENSSL_COMMAND` runs the binary of the host.
- Result: PASS. The run ended with exit code 0. The script stops with an error when a negative check does not refuse with exit code 1.

The output has no hash. The work folder is replaced here.

```text
Work folder: <work folder>
== 1. Throwaway keys (they stand in for the secrets and the dry-run pins)
openssl: OpenSSL 4.0.3 29 Sep 2026 (Library: OpenSSL 4.0.3 29 Sep 2026)
== 2. prepare: the version, the changelog and the notes
version=0.2.0
version_code=200
previous_tag=
notes: 100 lines, changelog has ## 0.2.0: 1
== 3. prepare: check the version against the last release (a dry run has none)
sequence=1
== 4. sign: sign the APK
== 5. sign: read the APK facts
signers: 1, debug signer gone: 0
APK certificate is the pinned test certificate: yes
package: name='dev.danielkindl.kynex' versionCode='200' versionName='0.2.0' platformBuildV
minSdkVersion:'36'
native-code: 'arm64-v8a' 'x86_64'
== 6. sign: write the manifest source and the ledger
passed: manifest source written
manifest source is already canonical: yes
sequence=1
== 7. sign: sign the manifest and the ledger
signatures: 64 bytes each
== 8. sign: write the ledger envelope and check the release
passed: the signed ledger verifies
passed: the release is complete
kynex-0.2.0.apk
kynex-manifest.json
kynex-manifest.json.sig
kynex-revocations.json
== 9. The next release: sequence 2 from the signed manifest and ledger
sequence=2
sequence=2
passed: the signed ledger verifies
== 10. Negative checks
problem: ExtraAsset
refused: extra asset
problem: NoReleaseNotes
refused: no notes
problem: ApkMismatch
refused: changed APK
problem: ManifestInvalid
refused: other pinned certificate
problem: ManifestInvalid
refused: production pins, not the test key
problem: VersionNotHigher
refused: same version again
problem: VersionCodeNotHigher
refused: same version code again
problem: LedgerInvalid
refused: ledger signature does not verify
problem: LedgerInvalid
refused: ledger --previous with a bad signature
== 11. Encrypted offline backup of the signing key, and the restore check
backup is not the plain keystore: yes
restored fingerprint equals the APK certificate: yes
a wrong passphrase does not decrypt: yes
== Dry run passed
```

The release notes are the 100 lines of the Unreleased section. The second release gets sequence 2 for the manifest (`next --previous-manifest`) and for the ledger (`ledger --previous`). The tool refuses an envelope whose ledger signature does not verify, and a previous ledger with a bad signature. With the production pins, the tool refuses the test manifest with `ManifestInvalid`, because `UpdateTrust.Production` is pinned since #82.

After the review, the script checks three more things. Each refusal must name the expected problem. The next manifest and ledger must have sequence 2. On exit, also after a failure, the script removes the temporary metadata key file and the encrypted backup. The re-run on the same APK passed with the same refusals, and no private key or backup was left in the work folder.

## NOT RUN

These steps need the owner. The environments, the secrets, the pins, the deploy key and the rulesets exist since 2026-12-09.

1. Approve dry run [48394655630](https://github.com/daniel-kindl/kynex/actions/runs/48394655630) in `release-dryrun`. It must sign, check the four assets and upload them, and it must not push, tag or publish.
2. Reject one sign wait in `release-dryrun`: nothing is signed.
3. Start the first release (`dry_run` off) and approve `sign` in `release`. It is the first run of the push with the deploy key and of `gh release create`.
4. Make the encrypted offline backup of the production keys, and do its restore check once each year.
5. A run with a failing required check, to see that `sign` does not start.

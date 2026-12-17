# Release workflow evidence

This record gives the evidence for issue #23, "Gate stable APK publishing". The decisions are in the [plan of issue #23](https://github.com/daniel-kindl/kynex/issues/23#issuecomment-7475715518). On 2026-12-07 the owner decided that the agent changes no repository setting. On 2026-12-09 the owner allowed the agent to set the keys, secrets, environments and rulesets of the one-button release. The in-app updater and its metadata were removed later, so the release has one asset, the signed APK. The [release workflow](../release/release-workflow.md) gives the current steps.

- Date: 2026-12-07, updated 2026-12-09 and with the removal of the updater.
- Run by: the agent on the owner's workstation.
- Keys: throwaway only in tests and dry runs. No production private key exists in the repository, in a test, in a log or in this record. The repository has only the public certificate pin.

## Summary

| Check | Result |
| --- | --- |
| Pull request and ordinary builds cannot read a production key or publish | PASS by the repository check. Only the `sign` job of `release.yml` reads a secret. `verify.yml` and `mutation.yml` have none. No workflow uses `pull_request_target` or `workflow_run`. |
| The protected environment waits for the owner before signing and publishing | PASS by the repository check: the `sign` job uses an environment, and only `sign` reads a secret. On 2026-12-09 the settings were read with the GitHub API: `release` and `release-dryrun` each have the owner as the required reviewer, allow only `main`, and administrators cannot bypass them. The `sign` job of dry run [48394655630](https://github.com/daniel-kindl/kynex/actions/runs/48394655630) waited for the owner in `release-dryrun`. A wait in `release` is NOT RUN until the first release. |
| Each failed required check blocks publication | PASS by the repository check: the `sign` job needs the reusable Verify workflow, `prepare` and `build`, and `release` needs `sign`. In dry run 48394655630, `sign` waited only after Verify, the Android host job, `prepare` and `build` passed. A run with a failing check is NOT RUN. |
| Exactly one universal APK, signed once with the pinned certificate, with the right version and notes | PASS by the release tool tests (`ReleaseCheckTests`, `ApkToolOutputTests`). The `check` step of `sign` on GitHub since the removal of the updater is NOT RUN until a dry run passes. |
| Version monotonicity | PASS by the tool tests (`ReleasePrepareTests`, `AppVersionTests`, `GitHistoryTests`): `prepare` refuses a version code that is not higher. |
| The pinned APK certificate | PASS by the tool tests. `ReleaseIdentity.CERTIFICATE_SHA256` pins the production certificate. A dry run takes its test pin from the repository variable `KYNEX_DRYRUN_CERTIFICATE_SHA256`. |
| No secret in a log or an artifact | PASS by review: the tool prints only categories. The keystore and the deploy key are written to 0600 files in the runner temp folder, and a trap removes them. The artifacts are `release-meta` (the prepared files), `unsigned-apk` (the debug-signed build, no secret) and `release-assets` (the signed APK). A log of a signing run on GitHub is NOT RUN. |
| Encrypted offline key recovery | NOT RUN. The owner's yearly check of the real backup is open. |

The repository check reads the workflow text. It does not run the workflow. It refuses the known ways to weaken the rules. Examples are `secrets: inherit`, `toJSON(secrets)` and `secrets['NAME']`, and an environment that can be empty. A job condition with `||` or a status function such as `always()` also fails. The protected environment, its required reviewer and its branch rule are the real gate.

## The release push

The one-button workflow first pushed the release commit and the tag from the `release` job with the `GITHUB_TOKEN`. That push cannot pass the rulesets of `main`. GitHub does not allow GitHub Actions as a bypass actor in a personal repository. So the push step of the `sign` job pushes with the write deploy key `KYNEX_RELEASE_DEPLOY_KEY`. It uses SSH with the pinned ed25519 host key of `github.com`. The step does not run in a dry run. The `release` job only creates the release with `--verify-tag`. See [allow the release push](../release/release-workflow.md#allow-the-release-push).

| Check | Result |
| --- | --- |
| `node scripts/check-release-workflow.mjs` | PASS, 3 workflows |
| `node --test scripts/check-release-workflow.test.mjs`: each test breaks one trust rule, among them the push only in the guarded step of `sign`, the deploy key only in that step, the allowed secrets of `sign`, weak host key checking, a push in `release`, `--verify-tag` and a draft on a continuation line | PASS, 82 tests |
| The pinned host key gives the published fingerprint `SHA256:+DiY3wvvV6TuJJhbpZisF/zLDA0zPMSvHdkr4UvCOqU` (`ssh-keygen -lf`) | PASS |
| The push with the deploy key and the ruleset bypass on GitHub | NOT RUN. Only a release run can do it. |
| `actionlint` 1.7.12 on the three workflows of `main` at `492b824`, checksum verified, on 2026-12-09 | PASS. Its shellcheck step is NOT RUN, because shellcheck is not installed. |

## NOT RUN

These steps need the owner. The environments, the secrets, the pin, the deploy key and the rulesets exist since 2026-12-09.

1. A dry run in `release-dryrun`. It must sign, check the APK and upload it, and it must not push, tag or publish.
2. Reject one sign wait in `release-dryrun`: nothing is signed.
3. Start the first release (`dry_run` off) and approve `sign` in `release`. It is the first run of the push with the deploy key and of `gh release create`.
4. Make the encrypted offline backup of the production keystore, and do its restore check once each year.
5. A run with a failing required check, to see that `sign` does not start.

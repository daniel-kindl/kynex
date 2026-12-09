# Update metadata evidence

This record gives the evidence for issue #20, "Verify release metadata". It covers the metadata part of AC-042, AC-044, AC-047 and AC-053 of the Kynex v0.6 specification in issue #5, and UPD-001 steps 1 to 4. Issue #21 adds the download and issue #22 adds the installation, so the checks before the installer are not part of this record.

- Date: 2026-12-06.
- Branch: `feat/20-verify-release-metadata`.
- Run by: the agent on the owner's workstation.
- Data: synthetic only. Each test makes its signing key at run time. No production private key exists in the repository, in a test or in this record.

## Summary

| Item | Result |
| --- | --- |
| Portable build with `-warnaserror` | PASS, 0 warnings |
| Portable tests | PASS. See the pull request for the count of the final run. |
| Format check with `--severity info` | PASS |
| Android host build with `-warnaserror`, and its format check | PASS. The host gets the new BouncyCastle package. It does not call the update check yet. |
| Ed25519 RFC 8032 test vectors 1 to 3 | PASS |
| Read-only check of the GitHub API contract | PASS. See [GitHub contract check](#github-contract-check). |
| Owner signing commands with `openssl` | NOT RUN. The workstation container has no `openssl`. `jq -cSj .` was checked and writes canonical JSON with no final newline. |
| Update check with the production key | NOT RUN. `UpdateTrust.Production` pins the production keys since #82, but no stable release of `daniel-kindl/kynex` is published yet. The app trusts only these pins and this repository, so a release elsewhere cannot stand in for it. |
| Device check | NOT RUN. The App updates screen of Home starts the check, but it needs a published release. The Pixel 9a was not used. The other device runs API 35 and cannot install the app. |
| Mutation tests with Stryker.NET | NOT RUN. A manual mutation check of the new code killed each mutant, apart from one equivalent mutant in `GitHubReleaseJson`. |

## Automated tests

| Behavior | Criteria | Tests |
| --- | --- | --- |
| Kynex ignores drafts, pre-releases, tags that are not stable versions, releases from another repository, releases with a missing or extra asset, assets that are not uploaded, and asset URLs that are not the release download URL. | AC-042 | `ReleaseCatalogTests` |
| The manifest and the ledger must be canonical JSON with the exact keys, the pinned repository, app ID and certificate, and a valid Ed25519 signature from the pinned key. A tampered byte, a wrong key, a wrong signature length and a non-canonical signature are refused. | AC-047 | `UpdateManifestTests`, `RevocationLedgerTests`, `CanonicalJsonTests`, `Ed25519MetadataVerifierTests` |
| A replayed or conflicting manifest or ledger is refused. A missing, replayed or conflicting ledger makes Kynex offer no release. A stored ledger that does not verify is not used. The store refuses a lower trusted sequence. | AC-047 | `ReleaseCatalogTests`, `RevocationTrackerTests`, `UpdateCheckerTests`, `UpdateCheckerStoredStateTests`, `SqliteUpdateStateStoreTests`, `UpdateCheckEndToEndTests` |
| A ledger older than 30 days, or more than 1 day in the future, is stale. A cached ledger is never fresh. | AC-047 | `RevocationTrackerTests`, `UpdateCheckerTests` |
| A revoked newest release is skipped with no manifest read, and the newer safe release is selected. A revoked APK hash is skipped. A revoked installed release gives a warning online and offline, by version or by APK hash, and a newer safe release stays selectable. | AC-053 | `UpdateCheckerTests`, `UpdateCheckEndToEndTests` |
| A fresh live ledger with a higher sequence revokes a published release with no change to its assets. Without a live ledger, Kynex reads the ledger asset of the newest release. | AC-053, issue #5 | `UpdateCheckerTests` |
| A scheduled check runs at most once per 24 h. A manual check skips the cooldown and the backoff, but not a rate limit. A failure backs off from 15 minutes, doubling, with jitter, to at most 24 h. A rate limit waits for `Retry-After` or `X-RateLimit-Reset`, at least 1 minute and at most 24 h. A stored instant more than 24 h ahead does not block a check. An unchanged list uses the conditional request cache. Offline, 403, 429 and 5xx answers, and a list with a missing or null field, return the cached status and never throw. | AC-044 | `UpdateCheckerTests`, `UpdateCheckerStoredStateTests`, `GitHubFailureTests`, `GitHubReleaseListTests` |
| A request has no `Authorization` header. It has a User-Agent, the API version and `If-None-Match` when an ETag is stored. A redirect to another host, to HTTP or past five hops is refused. A body above its limit is refused. A next page off the API host is refused. | AC-042 | `GitHubReleaseListTests`, `GitHubAssetTests`, `GitHubFailureTests` |
| The trusted sequences, the trusted ledger and the cached candidate survive a restart. A file from a newer build or with data that this build cannot read gives a store error, and the check offers no release. | AC-044, AC-047 | `SqliteUpdateStateStoreTests`, `UpdateCheckerTests`, `UpdateCheckEndToEndTests` |
| The log has the tag, the categories and the sequences. It has no URL, body, ETag value, path or exception text. | Observability | `UpdateCheckLogTests`, `UpdateCheckEndToEndTests` |

## GitHub contract check

The check used unauthenticated GET requests with no token, on 2026-12-06.

| Request | Result |
| --- | --- |
| `GET /repos/daniel-kindl/kynex/releases?per_page=100` | 200 with the body `[]`, an ETag and `x-ratelimit-limit: 60`. The repository has no release yet. |
| The same request with `If-None-Match` and the ETag | 304. `x-ratelimit-remaining` went down by 1, so a 304 counts against the unauthenticated limit. |
| `GET /repos/daniel-kindl/kynex/contents/release/kynex-revocations.json?ref=main` with `application/vnd.github.raw+json` | 404 with a JSON message. The live ledger does not exist yet. |
| `GET /repos/cli/cli/releases?per_page=1`, a public repository with releases | Each release has `url`, `tag_name`, `draft`, `prerelease` and `immutable`. Each asset has `name`, `state` (`uploaded`), `size`, `digest` (`sha256:` and 64 hex characters), `browser_download_url` and `url`. |
| `GET` of a `browser_download_url` of `cli/cli` | 302 to `release-assets.githubusercontent.com`. |

`FakeGitHub` in the tests uses this shape.

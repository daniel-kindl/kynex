# Security policy

Report vulnerabilities privately through [GitHub private vulnerability reporting](https://github.com/daniel-kindl/kynex/security/advisories/new).
Include the affected revision, the impact, and steps to reproduce the issue.
Remove credentials and personal information from the report.

## Backup files

A backup file with a password uses AES-256-GCM in chunks of 1 MiB. The key comes from PBKDF2-HMAC-SHA256 with 600,000 iterations and a 16-byte random salt for each file. Each chunk authenticates the header, so a changed or cut file fails. Kynex cannot recover a lost password. A backup file without a password is not encrypted, and each person who has it can read the workouts and the heart rate data. See the [backup and restore evidence](docs/evidence/backup-restore.md).

## Releases

A release is a signed APK on GitHub Releases. The in-app updater reads the latest release from the GitHub API over HTTPS with no token. It downloads the APK only from an HTTPS address on `github.com`. It keeps the file only when its size, and the SHA-256 digest when GitHub gives one, match the release. It follows a redirect only to HTTPS on a GitHub host. Before the Android installer gets the APK, its package name and its one signing certificate must match the installed app. Its version code must match the offered release. Android asks the user to confirm each install. Only the owner approves the signing, and the release workflow checks that the APK has the pinned signing certificate. Check the certificate SHA-256 of an APK before you install it. See the [release workflow](docs/release/release-workflow.md).

## Database export

Export database writes a plain SQLite copy of the history. It is not encrypted and holds heart rate data and sensor addresses. Keep the file private. A backup file with a password is the encrypted copy.

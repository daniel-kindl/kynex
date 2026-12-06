# Security policy

Report vulnerabilities privately through [GitHub private vulnerability reporting](https://github.com/daniel-kindl/kynex/security/advisories/new).
Include the affected revision, the impact, and steps to reproduce the issue.
Remove credentials and personal information from the report.

## Backup files

A backup file with a password uses AES-256-GCM in chunks of 1 MiB. The key comes from PBKDF2-HMAC-SHA256 with 600,000 iterations and a 16-byte random salt for each file. Each chunk authenticates the header, so a changed or cut file fails. Kynex cannot recover a lost password. A backup file without a password is not encrypted, and each person who has it can read the workouts and the heart rate data. See the [backup and restore evidence](docs/evidence/backup-restore.md).

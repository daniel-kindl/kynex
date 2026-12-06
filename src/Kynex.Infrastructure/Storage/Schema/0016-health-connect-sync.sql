-- The Health Connect sync (R-030 to R-033, HC-001, invariants 7 to 9). These tables keep the state of the sync only.
-- The local workout tables stay the authority, and a local command does not write these tables.

-- The ownership mapping of a Kynex workout in Health Connect. The client record IDs come from session_id, so the table
-- does not store them. exported_revision is the last revision that Health Connect confirmed. 0 means no confirmed write.
-- heart_rate_records is the highest number of heart rate records that a write reserved. A delete removes each of them.
-- deleted is 1 after Health Connect confirmed the delete of the records of a deleted workout.
-- The row stays after the delete of the workout, so a later run does not delete again.
CREATE TABLE health_export (
    session_id TEXT NOT NULL PRIMARY KEY,
    exported_revision INTEGER NOT NULL CHECK (exported_revision >= 0),
    heart_rate_records INTEGER NOT NULL CHECK (heart_rate_records >= 0),
    deleted INTEGER NOT NULL CHECK (deleted IN (0, 1))
) STRICT;

-- The persisted retry queue. One row is one change that Health Connect does not have yet.
-- operation: 0 writes the revision, 1 deletes the records. last_failure is the category of the last failed attempt.
-- terminal is 1 when Health Connect refused the change. The sync then tries it only after a correction or a manual retry.
CREATE TABLE health_queue (
    session_id TEXT NOT NULL PRIMARY KEY,
    operation INTEGER NOT NULL CHECK (operation IN (0, 1)),
    revision INTEGER NOT NULL CHECK (revision >= 1),
    attempts INTEGER NOT NULL CHECK (attempts >= 0),
    next_attempt_utc TEXT,
    last_failure INTEGER NOT NULL CHECK (last_failure BETWEEN 0 AND 6),
    terminal INTEGER NOT NULL CHECK (terminal IN (0, 1)),
    CHECK (terminal = 0 OR next_attempt_utc IS NULL)
) STRICT;

-- One row with the state of the sync. connected_utc is the first time that the user granted a Health Connect permission.
-- NULL means that the user never connected Health Connect.
CREATE TABLE health_sync_state (
    id INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    connected_utc TEXT
) STRICT;

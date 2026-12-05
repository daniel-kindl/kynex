-- A recording that ended with no stop (AC-020, invariant 5). Kynex writes 'interrupted' when the recording of the open
-- session starts again, for example after the process ended. It has no sensor. SQLite cannot change a CHECK
-- constraint, so this step builds the ledger table again and keeps each entry and its order.
CREATE TABLE heart_rate_entry_next (
    session_id TEXT NOT NULL REFERENCES workout_session (id),
    sequence INTEGER NOT NULL CHECK (sequence >= 1),
    kind TEXT NOT NULL CHECK (kind IN (
        'sample', 'connected', 'disconnected', 'reconnecting', 'stale', 'permission-denied', 'bluetooth-off',
        'source-changed', 'stopped', 'interrupted')),
    sensor_address TEXT REFERENCES heart_rate_sensor (address),
    received_utc TEXT NOT NULL,
    received_elapsed_ticks INTEGER NOT NULL,
    beats_per_minute INTEGER CHECK (beats_per_minute BETWEEN 0 AND 65535),
    contact TEXT CHECK (contact IN ('not-supported', 'not-detected', 'detected')),
    PRIMARY KEY (session_id, sequence),
    CHECK ((kind = 'sample') = (beats_per_minute IS NOT NULL)),
    CHECK ((kind = 'sample') = (contact IS NOT NULL)),
    CHECK (kind <> 'sample' OR sensor_address IS NOT NULL)
) STRICT;

INSERT INTO heart_rate_entry_next
    (session_id, sequence, kind, sensor_address, received_utc, received_elapsed_ticks, beats_per_minute, contact)
SELECT session_id, sequence, kind, sensor_address, received_utc, received_elapsed_ticks, beats_per_minute, contact
FROM heart_rate_entry;

DROP TABLE heart_rate_entry;
ALTER TABLE heart_rate_entry_next RENAME TO heart_rate_entry;

-- A ledger entry is an immutable source observation (invariant 3). No session edit can change it.
CREATE TRIGGER heart_rate_entry_immutable BEFORE UPDATE ON heart_rate_entry
BEGIN
    SELECT RAISE(ABORT, 'A heart rate entry cannot change.');
END;

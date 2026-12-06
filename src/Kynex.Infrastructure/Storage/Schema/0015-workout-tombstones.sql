-- An explicit deletion of a completed workout (R-013, invariant 3, BK-001, HC-001). A tombstone keeps only the
-- identifier of the deleted workout, the revision of the deletion and the time of the deletion. It has no health data.
-- A later backup and a later Health Connect sync use it to delete the workout in their copy.
CREATE TABLE workout_tombstone (
    session_id TEXT NOT NULL PRIMARY KEY,
    revision INTEGER NOT NULL CHECK (revision >= 2),
    deleted_utc TEXT NOT NULL
) STRICT;

-- A deleted workout cannot come back with the same identifier.
CREATE TRIGGER workout_tombstone_final BEFORE INSERT ON workout_session
WHEN EXISTS (SELECT 1 FROM workout_tombstone WHERE session_id = NEW.id)
BEGIN
    SELECT RAISE(ABORT, 'A deleted workout cannot come back.');
END;

-- A ledger entry is an immutable source observation (invariant 3). Only the explicit deletion of its workout removes it,
-- and that deletion writes the tombstone first.
CREATE TRIGGER heart_rate_entry_kept BEFORE DELETE ON heart_rate_entry
WHEN NOT EXISTS (SELECT 1 FROM workout_tombstone WHERE session_id = OLD.session_id)
BEGIN
    SELECT RAISE(ABORT, 'A heart rate entry is deleted only with its workout.');
END;

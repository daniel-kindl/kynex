-- Timed sets (R24). The lead-in before a timed set joins the global settings, so training_setting gets a second column.
-- The rest default of that table was NOT NULL, but a user can set the lead-in without a rest default. SQLite cannot drop
-- NOT NULL in place, and ALTER TABLE ADD COLUMN cannot carry a CHECK (see migration 10). So the table is built again with both
-- columns nullable, and it keeps its rows. NULL means that the user did not set the value.
CREATE TABLE training_setting_27 (
    id INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    rest_seconds INTEGER CHECK (rest_seconds BETWEEN 0 AND 86400),
    lead_in_seconds INTEGER CHECK (lead_in_seconds IN (0, 3, 5, 10))
) STRICT;

INSERT INTO training_setting_27 (id, rest_seconds) SELECT id, rest_seconds FROM training_setting;

DROP TABLE training_setting;

ALTER TABLE training_setting_27 RENAME TO training_setting;

-- Whether an exercise counts on past the target of a timed set until Stop. No row means that it does not. No foreign key:
-- built-in exercises are in the app code, not in the store.
CREATE TABLE exercise_timer (
    exercise_id TEXT NOT NULL PRIMARY KEY,
    overtime INTEGER NOT NULL CHECK (overtime IN (0, 1))
) STRICT;

-- The note that a timed set started. A session has at most one. Kynex writes it at Start and removes it at save, Stop,
-- finish and discard, so a row that the next process finds means that no set was saved. It never holds the ticking time.
-- The activity has no foreign key, because the user can remove the activity while its timer runs.
CREATE TABLE timed_set_marker (
    session_id TEXT NOT NULL PRIMARY KEY REFERENCES workout_session (id) ON DELETE CASCADE,
    activity_id TEXT NOT NULL,
    set_number INTEGER NOT NULL CHECK (set_number >= 1)
) STRICT;

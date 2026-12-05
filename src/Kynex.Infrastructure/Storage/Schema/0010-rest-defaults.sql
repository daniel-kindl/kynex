-- Rest defaults (P-003): a routine activity override, an exercise override and a global default.
-- A session activity keeps a copy of the override of its routine activity, so that a later routine change does not
-- change a workout that runs. NULL means no override.
-- These columns have no CHECK. See step 2 about ALTER TABLE ADD COLUMN with a CHECK. The store checks the values when
-- it reads them.
ALTER TABLE routine_activity ADD COLUMN rest_seconds INTEGER;

ALTER TABLE session_activity ADD COLUMN routine_rest_seconds INTEGER;

-- No foreign key: built-in exercises are in the app code, not in the store.
CREATE TABLE exercise_rest (
    exercise_id TEXT NOT NULL PRIMARY KEY,
    rest_seconds INTEGER NOT NULL CHECK (rest_seconds BETWEEN 0 AND 86400)
) STRICT;

-- One row at most. No row means the shipped global default of 90 seconds.
CREATE TABLE training_setting (
    id INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    rest_seconds INTEGER NOT NULL CHECK (rest_seconds BETWEEN 0 AND 86400)
) STRICT;

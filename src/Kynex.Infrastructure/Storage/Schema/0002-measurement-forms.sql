-- Each activity gets a measurement form, and a set keeps only the values of its form.
-- Schema 1 recorded only weight and reps, so its activities get the weight and reps form.
-- SQLite cannot add a CHECK column or drop NOT NULL in place, so both tables are rebuilt.
-- Do not use ALTER TABLE ADD COLUMN with a CHECK here: after it, Microsoft.Data.Sqlite does not
-- report an error of a later statement, so a failed step would commit.
-- Stop the step when a schema 1 set is outside the limits of the weight and reps form. The store could
-- not read such a set after the step, so the step fails and schema 1 keeps the data (C-017).
-- A valid weight is plain digits with at most one dot, at most 15 characters, more than 0 and at most 1000.
-- The guard table cannot take a count above 0, so its INSERT fails the step.
CREATE TABLE schema1_set_guard (invalid_sets INTEGER NOT NULL CHECK (invalid_sets = 0)) STRICT;

INSERT INTO schema1_set_guard (invalid_sets)
    SELECT count(*) FROM working_set
    WHERE NOT (
        weight_kilograms GLOB '*[0-9]*'
        AND weight_kilograms NOT GLOB '*[^0-9.]*'
        AND weight_kilograms NOT GLOB '*.*.*'
        AND length(weight_kilograms) <= 15
        AND CAST(weight_kilograms AS REAL) > 0
        AND CAST(weight_kilograms AS REAL) <= 1000
        AND repetitions BETWEEN 1 AND 1000);

DROP TABLE schema1_set_guard;

-- Foreign keys are on. The old tables get new names first, so that SQLite moves the reference of
-- the old sets to the old activities. The new tables then take the original names.
ALTER TABLE working_set RENAME TO working_set_v1;

ALTER TABLE session_activity RENAME TO session_activity_v1;

CREATE TABLE session_activity (
    id TEXT NOT NULL PRIMARY KEY,
    session_id TEXT NOT NULL REFERENCES workout_session (id),
    ordinal INTEGER NOT NULL,
    exercise_name TEXT NOT NULL,
    measurement_form TEXT NOT NULL
        CHECK (measurement_form IN ('weight-and-reps', 'reps', 'assisted-reps', 'duration', 'weight-and-duration', 'bodyweight')),
    UNIQUE (session_id, ordinal)
) STRICT;

INSERT INTO session_activity (id, session_id, ordinal, exercise_name, measurement_form)
    SELECT id, session_id, ordinal, exercise_name, 'weight-and-reps' FROM session_activity_v1;

CREATE TABLE working_set (
    id TEXT NOT NULL PRIMARY KEY,
    activity_id TEXT NOT NULL REFERENCES session_activity (id),
    ordinal INTEGER NOT NULL,
    weight_kilograms TEXT,
    repetitions INTEGER,
    duration_seconds INTEGER,
    completed_utc TEXT NOT NULL,
    UNIQUE (activity_id, ordinal)
) STRICT;

INSERT INTO working_set (id, activity_id, ordinal, weight_kilograms, repetitions, completed_utc)
    SELECT id, activity_id, ordinal, weight_kilograms, repetitions, completed_utc FROM working_set_v1;

DROP TABLE working_set_v1;

DROP TABLE session_activity_v1;

-- Routines: reusable workout definitions (R-006). A routine is separate from each workout session, so a
-- change to one never changes the other.
-- A routine activity keeps a snapshot of its exercise, as a session activity does (step 4).
-- No foreign key to an exercise: built-in exercises are in the app code, not in the store.
CREATE TABLE routine (
    id TEXT NOT NULL PRIMARY KEY,
    name TEXT NOT NULL
) STRICT;

CREATE TABLE routine_activity (
    id TEXT NOT NULL PRIMARY KEY,
    routine_id TEXT NOT NULL REFERENCES routine (id),
    ordinal INTEGER NOT NULL,
    exercise_name TEXT NOT NULL,
    measurement_form TEXT NOT NULL
        CHECK (measurement_form IN ('weight-and-reps', 'reps', 'assisted-reps', 'duration', 'weight-and-duration', 'bodyweight')),
    exercise_id TEXT,
    builtin_key TEXT,
    UNIQUE (routine_id, ordinal)
) STRICT;

-- A target is a proposed set of a routine activity. It has the values of the form of its activity.
CREATE TABLE routine_target (
    activity_id TEXT NOT NULL REFERENCES routine_activity (id),
    ordinal INTEGER NOT NULL,
    weight_kilograms TEXT,
    repetitions INTEGER,
    duration_seconds INTEGER,
    PRIMARY KEY (activity_id, ordinal)
) STRICT;

CREATE TABLE workout_session (
    id TEXT NOT NULL PRIMARY KEY,
    state TEXT NOT NULL CHECK (state IN ('draft', 'active', 'paused', 'completed', 'discarded'))
) STRICT;

-- At most one session is active or paused (P-004). Each open row has the same key.
CREATE UNIQUE INDEX workout_session_one_open
    ON workout_session ((state IN ('active', 'paused')))
    WHERE state IN ('active', 'paused');

CREATE TABLE session_active_period (
    session_id TEXT NOT NULL REFERENCES workout_session (id),
    ordinal INTEGER NOT NULL,
    started_utc TEXT NOT NULL,
    ended_utc TEXT,
    PRIMARY KEY (session_id, ordinal)
) STRICT;

CREATE TABLE session_activity (
    id TEXT NOT NULL PRIMARY KEY,
    session_id TEXT NOT NULL REFERENCES workout_session (id),
    ordinal INTEGER NOT NULL,
    exercise_name TEXT NOT NULL,
    UNIQUE (session_id, ordinal)
) STRICT;

CREATE TABLE working_set (
    id TEXT NOT NULL PRIMARY KEY,
    activity_id TEXT NOT NULL REFERENCES session_activity (id),
    ordinal INTEGER NOT NULL,
    weight_kilograms TEXT NOT NULL,
    repetitions INTEGER NOT NULL,
    completed_utc TEXT NOT NULL,
    UNIQUE (activity_id, ordinal)
) STRICT;

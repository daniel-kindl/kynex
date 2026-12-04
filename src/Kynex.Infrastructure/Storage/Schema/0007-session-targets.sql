-- A session activity from a routine or a repeat keeps its targets: the proposed starting values of its sets.
-- The targets are a copy. A later change to the routine does not change them.
CREATE TABLE session_target (
    activity_id TEXT NOT NULL REFERENCES session_activity (id),
    ordinal INTEGER NOT NULL,
    weight_kilograms TEXT,
    repetitions INTEGER,
    duration_seconds INTEGER,
    PRIMARY KEY (activity_id, ordinal)
) STRICT;

-- An open session has at most one rest timer: the rest after its last recorded set. Kynex writes the row when the rest
-- starts, when the user adjusts or skips it, and when the session ends. It never writes while the rest counts down.
-- The remaining time comes from started_utc, duration_seconds and the active periods of the session.
CREATE TABLE session_rest (
    session_id TEXT NOT NULL PRIMARY KEY REFERENCES workout_session (id),
    activity_id TEXT NOT NULL REFERENCES session_activity (id),
    started_utc TEXT NOT NULL,
    duration_seconds INTEGER NOT NULL CHECK (duration_seconds BETWEEN 0 AND 86400)
) STRICT;

-- A cardio activity has no exercise snapshot and no sets, so it has its own table. The ordinal of an activity is
-- its place among all activities of the session: strength activities and cardio activities share one order.
-- An absent distance, resistance or heart rate is NULL. Kynex never stores an absent value as 0.
-- started_utc and stopped_utc are the own period of the cardio activity. Both are NULL before the start, and
-- stopped_utc is NULL while it runs. Kynex writes them only at the start and the stop, never while it runs.
CREATE TABLE session_cardio (
    id TEXT NOT NULL PRIMARY KEY,
    session_id TEXT NOT NULL REFERENCES workout_session (id),
    ordinal INTEGER NOT NULL,
    cardio_type TEXT NOT NULL CHECK (cardio_type IN ('indoor-cycling', 'running', 'walking', 'generic-cardio')),
    distance_metres INTEGER CHECK (distance_metres BETWEEN 1 AND 1000000),
    resistance_level INTEGER CHECK (resistance_level BETWEEN 1 AND 1000),
    average_heart_rate_bpm INTEGER CHECK (average_heart_rate_bpm BETWEEN 20 AND 300),
    peak_heart_rate_bpm INTEGER CHECK (peak_heart_rate_bpm BETWEEN 20 AND 300),
    started_utc TEXT,
    stopped_utc TEXT,
    CHECK (started_utc IS NOT NULL OR stopped_utc IS NULL),
    UNIQUE (session_id, ordinal)
) STRICT;

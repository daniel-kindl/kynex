-- A routine can hold cardio activities. A cardio activity of a routine has only its cardio type. It has no exercise
-- snapshot, targets or rest, so it has its own table, as session_cardio does for a session. The ordinal of an activity
-- is its place among all activities of the routine: strength activities and cardio activities share one order.
-- The step only adds a table, so the existing routines, workouts and history stay as they are.
CREATE TABLE routine_cardio (
    id TEXT NOT NULL PRIMARY KEY,
    routine_id TEXT NOT NULL REFERENCES routine (id),
    ordinal INTEGER NOT NULL,
    cardio_type TEXT NOT NULL CHECK (cardio_type IN ('indoor-cycling', 'running', 'walking', 'generic-cardio')),
    UNIQUE (routine_id, ordinal)
) STRICT;

-- The custom exercises of the user. Built-in exercises are in the app code, not in the store.
-- An archived exercise stays, so that history and backup keep it.
CREATE TABLE custom_exercise (
    id TEXT NOT NULL PRIMARY KEY,
    name TEXT NOT NULL,
    measurement_form TEXT NOT NULL
        CHECK (measurement_form IN ('weight-and-reps', 'reps', 'assisted-reps', 'duration', 'weight-and-duration', 'bodyweight')),
    archived INTEGER NOT NULL CHECK (archived IN (0, 1))
) STRICT;

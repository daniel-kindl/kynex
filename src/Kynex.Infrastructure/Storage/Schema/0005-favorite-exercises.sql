-- The favorite exercises of the user, built-in or custom.
-- No foreign key: built-in exercises are in the app code, not in the store.
CREATE TABLE favorite_exercise (
    exercise_id TEXT NOT NULL PRIMARY KEY
) STRICT;

-- Workout progress (#15): warm-up sets, heart rate zone settings and the zone snapshot of each workout (AC-008, P-002,
-- HR-001 step 6).

-- warmup is 1 for a warm-up set and 0 for a working set. Progress leaves a warm-up set out. The column has no CHECK. See
-- step 2 about ALTER TABLE ADD COLUMN with a CHECK. The store checks the value when it reads it.
ALTER TABLE working_set ADD COLUMN warmup INTEGER NOT NULL DEFAULT 0;

-- The zone settings of the user. One row at most. No row means the shipped settings: no age, no maximum and the
-- percentages 50, 60, 70, 80, 90 and 100, so the zones are not configured.
CREATE TABLE heart_rate_zone_setting (
    id INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    age INTEGER CHECK (age IS NULL OR age BETWEEN 13 AND 100),
    maximum_bpm INTEGER CHECK (maximum_bpm IS NULL OR maximum_bpm BETWEEN 100 AND 250),
    percent_0 INTEGER NOT NULL CHECK (percent_0 >= 30),
    percent_1 INTEGER NOT NULL CHECK (percent_1 > percent_0),
    percent_2 INTEGER NOT NULL CHECK (percent_2 > percent_1),
    percent_3 INTEGER NOT NULL CHECK (percent_3 > percent_2),
    percent_4 INTEGER NOT NULL CHECK (percent_4 > percent_3),
    percent_5 INTEGER NOT NULL CHECK (percent_5 > percent_4 AND percent_5 <= 100)
) STRICT;

-- The zone views of a workout. Revision 0 is the snapshot that the workout froze when it started. An explicit
-- "Recalculate using current zones" adds the next revision, a derived view. The newest revision is the view that shows.
-- source is 'none' when the zones were not configured, 'age' for the estimate 220 - age, and 'maximum' for an entered
-- maximum. The boundaries are in bpm, so a later settings change never changes a row.
CREATE TABLE session_zone_view (
    session_id TEXT NOT NULL REFERENCES workout_session (id),
    revision INTEGER NOT NULL CHECK (revision >= 0),
    source TEXT NOT NULL CHECK (source IN ('none', 'age', 'maximum')),
    maximum_bpm INTEGER,
    boundary_0 INTEGER,
    boundary_1 INTEGER,
    boundary_2 INTEGER,
    boundary_3 INTEGER,
    boundary_4 INTEGER,
    boundary_5 INTEGER,
    created_utc TEXT NOT NULL,
    PRIMARY KEY (session_id, revision),
    CHECK (
        (source = 'none' AND maximum_bpm IS NULL AND boundary_0 IS NULL AND boundary_1 IS NULL AND boundary_2 IS NULL
            AND boundary_3 IS NULL AND boundary_4 IS NULL AND boundary_5 IS NULL)
        OR (source <> 'none' AND maximum_bpm > 0 AND boundary_0 > 0 AND boundary_1 > boundary_0
            AND boundary_2 > boundary_1 AND boundary_3 > boundary_2 AND boundary_4 > boundary_3 AND boundary_5 > boundary_4))
) STRICT;

-- A zone view never changes. A recalculation adds a row.
CREATE TRIGGER session_zone_view_fixed BEFORE UPDATE ON session_zone_view
BEGIN
    SELECT RAISE(ABORT, 'A zone view never changes.');
END;

-- Only the explicit deletion of its workout removes a zone view, and that deletion writes the tombstone first.
CREATE TRIGGER session_zone_view_kept BEFORE DELETE ON session_zone_view
WHEN NOT EXISTS (SELECT 1 FROM workout_tombstone WHERE session_id = OLD.session_id)
BEGIN
    SELECT RAISE(ABORT, 'A zone view is deleted only with its workout.');
END;

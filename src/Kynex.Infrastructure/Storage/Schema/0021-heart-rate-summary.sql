-- The stored heart rate summary of a completed workout (#101). The workout detail reads it in place of the samples.
-- The summary is derived data. A row counts only while the workout has session_revision and its newest zone view has
-- zone_revision (-1 when the workout has no zone view). Else a read calculates the summary from the samples again and
-- saves it. A delete of the workout removes its row. A restore removes each row. A backup has no row.
-- The step adds no row: a read saves the summary of a workout the first time that it reads the workout.
-- coverage_percent and average_bpm are exact decimals as invariant text. The times are in ticks.
CREATE TABLE heart_rate_summary (
    session_id TEXT NOT NULL PRIMARY KEY REFERENCES workout_session (id),
    session_revision INTEGER NOT NULL CHECK (session_revision >= 1),
    zone_revision INTEGER NOT NULL CHECK (zone_revision >= -1),
    eligible_ticks INTEGER NOT NULL CHECK (eligible_ticks >= 0),
    covered_ticks INTEGER NOT NULL CHECK (covered_ticks >= 0),
    coverage_percent TEXT NOT NULL,
    average_bpm TEXT,
    peak_bpm INTEGER,
    zone_state INTEGER NOT NULL CHECK (zone_state BETWEEN 0 AND 2),
    zone_1_ticks INTEGER NOT NULL CHECK (zone_1_ticks >= 0),
    zone_2_ticks INTEGER NOT NULL CHECK (zone_2_ticks >= 0),
    zone_3_ticks INTEGER NOT NULL CHECK (zone_3_ticks >= 0),
    zone_4_ticks INTEGER NOT NULL CHECK (zone_4_ticks >= 0),
    zone_5_ticks INTEGER NOT NULL CHECK (zone_5_ticks >= 0),
    out_of_range_ticks INTEGER NOT NULL CHECK (out_of_range_ticks >= 0)
) STRICT;

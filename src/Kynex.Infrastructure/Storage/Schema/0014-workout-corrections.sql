-- Corrections of a completed workout (R-011, invariants 9 and 11).
-- revision is the local revision of the workout: 1 for a new workout, and one more after each committed correction.
-- notes are the notes of the workout. NULL means no notes.
-- utc_offset_minutes is the UTC offset of the local time at the start. History shows the workout in this offset.
-- NULL means a workout from before this step: it shows in the time zone of the device.
-- These columns have no CHECK. See step 2 about ALTER TABLE ADD COLUMN with a CHECK. The store checks the values when
-- it reads them.
ALTER TABLE workout_session ADD COLUMN revision INTEGER NOT NULL DEFAULT 1;

ALTER TABLE workout_session ADD COLUMN notes TEXT;

ALTER TABLE workout_session ADD COLUMN utc_offset_minutes INTEGER;

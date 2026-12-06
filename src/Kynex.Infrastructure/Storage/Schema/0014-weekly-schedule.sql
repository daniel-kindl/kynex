-- The weekly schedule (UC-08, R-022, R-023). It is separate from the workout records: no workout table changes, and
-- no workout row refers to an assignment. An assignment refers to a routine and nothing else refers to an assignment
-- except the rows below, so a move or a skip changes no routine and no workout.
-- weekday is the DayOfWeek value: 0 is Sunday and 6 is Saturday.
-- reminder_minutes is the local time of the reminder in whole minutes after midnight. NULL means no reminder.
CREATE TABLE schedule_assignment (
    id TEXT NOT NULL PRIMARY KEY,
    routine_id TEXT NOT NULL REFERENCES routine (id),
    weekday INTEGER NOT NULL CHECK (weekday BETWEEN 0 AND 6),
    reminder_minutes INTEGER CHECK (reminder_minutes BETWEEN 0 AND 1439),
    UNIQUE (routine_id, weekday)
) STRICT;

-- A skipped occurrence of an assignment. occurrence_date is the local date as yyyy-MM-dd.
CREATE TABLE schedule_skip (
    assignment_id TEXT NOT NULL REFERENCES schedule_assignment (id) ON DELETE CASCADE,
    occurrence_date TEXT NOT NULL,
    PRIMARY KEY (assignment_id, occurrence_date)
) STRICT;

-- One row at most. No row means that the reminders are off (P-006).
CREATE TABLE schedule_setting (
    id INTEGER NOT NULL PRIMARY KEY CHECK (id = 1),
    reminders_enabled INTEGER NOT NULL CHECK (reminders_enabled IN (0, 1))
) STRICT;

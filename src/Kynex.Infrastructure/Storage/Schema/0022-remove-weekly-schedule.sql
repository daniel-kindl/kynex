-- The weekly schedule and the workout reminders are gone from the product. Step 16 made these four tables. No workout,
-- set, heart rate entry or routine row refers to them, so dropping them keeps all workout data. The children go first,
-- because reminder_decision and schedule_skip refer to schedule_assignment, and schedule_assignment refers to routine.
DROP TABLE reminder_decision;

DROP TABLE schedule_skip;

DROP TABLE schedule_assignment;

DROP TABLE schedule_setting;

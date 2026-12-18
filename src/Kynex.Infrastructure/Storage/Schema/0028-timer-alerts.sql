-- Timer alerts (R24). The setting that tells how a timed set and a rest end joins training_setting as a nullable column.
-- NULL means that the user did not set it, so the shipped default (sound and vibration) applies. ALTER TABLE ADD COLUMN
-- cannot carry a CHECK (see migration 10). The store checks the text when it reads it and ignores a value that it does not know.
ALTER TABLE training_setting ADD COLUMN timer_alert TEXT;

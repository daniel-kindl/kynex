-- Timer alerts (R24). The setting that tells how a timed set and a rest end joins training_setting as a nullable column.
-- NULL means that the user did not set it, so the shipped default (sound and vibration) applies. ALTER TABLE ADD COLUMN
-- could carry a CHECK, but this column has none: the store checks the text when it reads it and ignores a value that it does not know,
-- so a backup from a newer build never fails on it.
ALTER TABLE training_setting ADD COLUMN timer_alert TEXT;

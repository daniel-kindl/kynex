-- An activity keeps a snapshot of its exercise: the name and form (step 2), the catalog identifier and
-- the built-in key. Schema 1 activities have no identifier and no key.
-- No foreign key: built-in exercises are in the app code, not in the store.
-- These columns have no CHECK. See step 2 about ALTER TABLE ADD COLUMN with a CHECK.
ALTER TABLE session_activity ADD COLUMN exercise_id TEXT;

ALTER TABLE session_activity ADD COLUMN builtin_key TEXT;

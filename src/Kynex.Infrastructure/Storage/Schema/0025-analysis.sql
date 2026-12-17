CREATE INDEX working_set_completed_utc ON working_set (completed_utc);
CREATE INDEX session_activity_exercise_id ON session_activity (exercise_id);
CREATE INDEX session_activity_builtin_key ON session_activity (builtin_key);
CREATE INDEX session_active_period_started_utc ON session_active_period (started_utc);

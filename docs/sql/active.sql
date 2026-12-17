-- How many active seconds per workout? Excludes pauses, includes timers and warm-ups.
-- Latest completed revisions only. Excludes open and discarded sessions.
-- Local start date uses the saved offset, UTC if missing.
WITH workouts AS (
  SELECT w.id, date(min(p.started_utc), coalesce(w.utc_offset_minutes, 0) || ' minutes') AS day
  FROM workout_session w JOIN session_active_period p ON p.session_id = w.id
  WHERE w.state = 'completed'
  GROUP BY w.id
)
SELECT day, cast(round(sum(julianday(ended_utc) - julianday(started_utc)) * 86400) AS INTEGER) AS seconds
FROM workouts w JOIN session_active_period p ON p.session_id = w.id
GROUP BY w.id ORDER BY day, w.id;

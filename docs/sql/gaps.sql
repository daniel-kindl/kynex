-- Which workouts have explicit sensor gaps, even during pauses? Silent missing samples can escape detection.
-- Latest completed revisions only. Excludes open and discarded sessions.
-- Local start date uses the saved offset, UTC if missing.
WITH workouts AS (
  SELECT w.id, date(min(p.started_utc), coalesce(w.utc_offset_minutes, 0) || ' minutes') AS day
  FROM workout_session w JOIN session_active_period p ON p.session_id = w.id
  WHERE w.state = 'completed'
  GROUP BY w.id
)
SELECT day FROM workouts w WHERE EXISTS (
  SELECT 1 FROM heart_rate_entry h WHERE h.session_id = w.id
    AND kind IN ('stale', 'disconnected', 'interrupted')
) ORDER BY day, w.id;

-- How did running seconds per km change? Require distance and timed active overlap. Exclude pauses.
-- Latest completed revisions only. Excludes open and discarded sessions.
-- Local start date uses the saved offset, UTC if missing.
WITH workouts AS (
  SELECT w.id, date(min(p.started_utc), coalesce(w.utc_offset_minutes, 0) || ' minutes') AS day
  FROM workout_session w JOIN session_active_period p ON p.session_id = w.id
  WHERE w.state = 'completed'
  GROUP BY w.id
)
SELECT day, cast(round(sum(julianday(min(c.stopped_utc, p.ended_utc))
       - julianday(max(c.started_utc, p.started_utc))) * 86400000 / c.distance_metres) AS INTEGER) AS seconds_per_km
FROM workouts w JOIN session_cardio c ON c.session_id = w.id
JOIN session_active_period p ON p.session_id = w.id
WHERE c.cardio_type = 'running' AND c.distance_metres > 0
  AND c.started_utc < p.ended_utc AND c.stopped_utc > p.started_utc
GROUP BY c.id HAVING seconds_per_km > 0 ORDER BY day, c.id;

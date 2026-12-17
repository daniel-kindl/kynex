-- What was mean bpm on runs of comparable metres? Compare equal distances.
-- Active samples only, no gap filling. Sample mean gives dense intervals more weight than HR-001.
-- Latest completed revisions only. Excludes open and discarded sessions.
-- Local start date uses the saved offset, UTC if missing.
WITH workouts AS (
  SELECT w.id, date(min(p.started_utc), coalesce(w.utc_offset_minutes, 0) || ' minutes') AS day
  FROM workout_session w JOIN session_active_period p ON p.session_id = w.id
  WHERE w.state = 'completed'
  GROUP BY w.id
)
SELECT day, distance_metres, cast(round(avg(h.beats_per_minute)) AS INTEGER) AS mean_bpm
FROM workouts w JOIN session_cardio c ON c.session_id = w.id
JOIN session_active_period p ON p.session_id = w.id
JOIN heart_rate_entry h ON h.session_id = w.id
WHERE c.cardio_type = 'running' AND distance_metres IS NOT NULL
  AND h.kind = 'sample' AND h.contact <> 'not-detected' AND h.beats_per_minute BETWEEN 20 AND 300
  AND h.received_utc >= max(c.started_utc, p.started_utc)
  AND h.received_utc < min(c.stopped_utc, p.ended_utc)
GROUP BY c.id ORDER BY day, c.id;

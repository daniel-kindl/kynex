-- How far did bpm fall after cardio? Nearest active samples within 3 s of stop and +60 s.
-- Omit missing pairs. Subsequent exercise or a pause between readings can affect the drop.
-- Latest completed revisions only. Excludes open and discarded sessions.
-- Local start date uses the saved offset, UTC if missing.
WITH workouts AS (
  SELECT w.id, date(min(p.started_utc), coalesce(w.utc_offset_minutes, 0) || ' minutes') AS day
  FROM workout_session w JOIN session_active_period p ON p.session_id = w.id
  WHERE w.state = 'completed'
  GROUP BY w.id
), samples AS (
  SELECT day, c.id, h.sequence, h.beats_per_minute AS bpm,
         (julianday(h.received_utc) - julianday(c.stopped_utc)) * 86400 AS seconds
  FROM workouts w JOIN session_cardio c ON c.session_id = w.id
  JOIN session_active_period p ON p.session_id = w.id
  JOIN heart_rate_entry h ON h.session_id = w.id
  WHERE h.kind = 'sample' AND h.contact <> 'not-detected' AND h.beats_per_minute BETWEEN 20 AND 300
    AND h.received_utc >= p.started_utc AND h.received_utc < p.ended_utc
), targets(t) AS (VALUES (0), (60)), ranked AS (
  SELECT *, row_number() OVER (PARTITION BY id, t ORDER BY abs(seconds - t), sequence) AS position
  FROM samples CROSS JOIN targets WHERE abs(seconds - t) <= 3.00005
)
SELECT day, sum(CASE t WHEN 0 THEN bpm ELSE -bpm END) AS drop_bpm
FROM ranked WHERE position = 1 GROUP BY id HAVING count(*) = 2 ORDER BY day, id;

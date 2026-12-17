-- How did daily maximum bench kg change in six months ending :as_of (YYYY-MM-DD)?
-- Latest completed revisions only. Excludes open and discarded sessions.
-- Local start date uses the saved offset, UTC if missing.
-- Excludes warm-ups. Uses logged values even across pauses.
WITH workouts AS (
  SELECT w.id, date(min(p.started_utc), coalesce(w.utc_offset_minutes, 0) || ' minutes') AS day
  FROM workout_session w JOIN session_active_period p ON p.session_id = w.id
  WHERE w.state = 'completed'
  GROUP BY w.id
), efforts AS (
  SELECT w.day, w.id AS workout, a.exercise_name, a.exercise_id, a.builtin_key,
         a.measurement_form, s.*, cast(s.weight_kilograms AS NUMERIC) AS kg
  FROM workouts w JOIN session_activity a ON a.session_id = w.id
  JOIN working_set s ON s.activity_id = a.id
  WHERE s.warmup = 0
)
SELECT day, max(kg) AS max_kg FROM efforts
WHERE builtin_key = 'bench-press' AND day BETWEEN date(:as_of, '-6 months') AND :as_of
GROUP BY day ORDER BY day;

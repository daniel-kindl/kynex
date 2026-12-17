-- How many workouts per exercise? Legacy names stand in for missing IDs. Latest label shown.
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
), named AS (
  SELECT *, coalesce(exercise_id, exercise_name) AS identity_key,
         first_value(exercise_name) OVER (PARTITION BY coalesce(exercise_id, exercise_name)
           ORDER BY completed_utc DESC, id) AS label
  FROM efforts
)
SELECT label, count(DISTINCT workout) AS sessions FROM named
GROUP BY identity_key ORDER BY label, identity_key;

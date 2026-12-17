-- How many kg x reps per primary muscle? Split evenly. Custom and unknown lifts remain unassigned.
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
), shares AS (
  SELECT builtin_key, muscle, count(*) OVER (PARTITION BY builtin_key) AS groups_count
  FROM builtin_muscle
)
SELECT coalesce(muscle, 'Unassigned') AS target,
       sum(kg * repetitions * 1.0 / coalesce(groups_count, 1)) AS volume
FROM efforts LEFT JOIN shares USING (builtin_key)
WHERE measurement_form = 'weight-and-reps' GROUP BY target ORDER BY target;

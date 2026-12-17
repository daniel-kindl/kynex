-- Which consecutive Monday weeks had at least one workout? Any completed workout counts.
-- Latest completed revisions only. Excludes open and discarded sessions.
-- Local start date uses the saved offset, UTC if missing.
WITH workouts AS (
  SELECT w.id, date(min(p.started_utc), coalesce(w.utc_offset_minutes, 0) || ' minutes') AS day
  FROM workout_session w JOIN session_active_period p ON p.session_id = w.id
  WHERE w.state = 'completed'
  GROUP BY w.id
), weeks AS (
  SELECT DISTINCT date(day, '-6 days', 'weekday 1') AS monday FROM workouts
), streaks AS (
  SELECT monday, julianday(monday) - 7 * row_number() OVER (ORDER BY monday) AS streak FROM weeks
)
SELECT min(monday) AS first_week, count(*) AS weeks FROM streaks GROUP BY streak ORDER BY first_week;

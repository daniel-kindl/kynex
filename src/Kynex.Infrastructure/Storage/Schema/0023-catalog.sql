CREATE TABLE builtin_exercise (
    builtin_key TEXT PRIMARY KEY,
    exercise_id TEXT NOT NULL UNIQUE,
    name TEXT NOT NULL,
    measurement_form TEXT NOT NULL
) STRICT;

CREATE TABLE builtin_muscle (
    builtin_key TEXT NOT NULL REFERENCES builtin_exercise,
    muscle TEXT NOT NULL,
    PRIMARY KEY (builtin_key, muscle)
) STRICT;

INSERT INTO builtin_exercise VALUES ('back-squat', '6b796e78-0000-8000-8000-000000000001', 'Back squat', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('back-squat', 'Quadriceps');
INSERT INTO builtin_muscle VALUES ('back-squat', 'Glutes');
INSERT INTO builtin_exercise VALUES ('front-squat', '6b796e78-0000-8000-8000-000000000002', 'Front squat', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('front-squat', 'Quadriceps');
INSERT INTO builtin_exercise VALUES ('goblet-squat', '6b796e78-0000-8000-8000-000000000003', 'Goblet squat', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('goblet-squat', 'Quadriceps');
INSERT INTO builtin_muscle VALUES ('goblet-squat', 'Glutes');
INSERT INTO builtin_exercise VALUES ('bench-press', '6b796e78-0000-8000-8000-000000000004', 'Bench press', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('bench-press', 'Chest');
INSERT INTO builtin_muscle VALUES ('bench-press', 'Triceps');
INSERT INTO builtin_exercise VALUES ('incline-dumbbell-press', '6b796e78-0000-8000-8000-000000000005', 'Incline dumbbell press', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('incline-dumbbell-press', 'Chest');
INSERT INTO builtin_muscle VALUES ('incline-dumbbell-press', 'Shoulders');
INSERT INTO builtin_exercise VALUES ('dumbbell-bench-press', '6b796e78-0000-8000-8000-000000000006', 'Dumbbell bench press', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('dumbbell-bench-press', 'Chest');
INSERT INTO builtin_muscle VALUES ('dumbbell-bench-press', 'Triceps');
INSERT INTO builtin_exercise VALUES ('overhead-press', '6b796e78-0000-8000-8000-000000000007', 'Overhead press', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('overhead-press', 'Shoulders');
INSERT INTO builtin_muscle VALUES ('overhead-press', 'Triceps');
INSERT INTO builtin_exercise VALUES ('dumbbell-shoulder-press', '6b796e78-0000-8000-8000-000000000008', 'Dumbbell shoulder press', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('dumbbell-shoulder-press', 'Shoulders');
INSERT INTO builtin_muscle VALUES ('dumbbell-shoulder-press', 'Triceps');
INSERT INTO builtin_exercise VALUES ('deadlift', '6b796e78-0000-8000-8000-000000000009', 'Deadlift', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('deadlift', 'Hamstrings');
INSERT INTO builtin_muscle VALUES ('deadlift', 'Glutes');
INSERT INTO builtin_muscle VALUES ('deadlift', 'Back');
INSERT INTO builtin_exercise VALUES ('romanian-deadlift', '6b796e78-0000-8000-8000-00000000000a', 'Romanian deadlift', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('romanian-deadlift', 'Hamstrings');
INSERT INTO builtin_muscle VALUES ('romanian-deadlift', 'Glutes');
INSERT INTO builtin_exercise VALUES ('hip-thrust', '6b796e78-0000-8000-8000-00000000000b', 'Hip thrust', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('hip-thrust', 'Glutes');
INSERT INTO builtin_exercise VALUES ('barbell-row', '6b796e78-0000-8000-8000-00000000000c', 'Barbell row', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('barbell-row', 'Back');
INSERT INTO builtin_exercise VALUES ('dumbbell-row', '6b796e78-0000-8000-8000-00000000000d', 'Dumbbell row', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('dumbbell-row', 'Back');
INSERT INTO builtin_exercise VALUES ('lat-pulldown', '6b796e78-0000-8000-8000-00000000000e', 'Lat pulldown', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('lat-pulldown', 'Back');
INSERT INTO builtin_exercise VALUES ('seated-cable-row', '6b796e78-0000-8000-8000-00000000000f', 'Seated cable row', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('seated-cable-row', 'Back');
INSERT INTO builtin_exercise VALUES ('leg-press', '6b796e78-0000-8000-8000-000000000010', 'Leg press', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('leg-press', 'Quadriceps');
INSERT INTO builtin_muscle VALUES ('leg-press', 'Glutes');
INSERT INTO builtin_exercise VALUES ('leg-extension', '6b796e78-0000-8000-8000-000000000011', 'Leg extension', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('leg-extension', 'Quadriceps');
INSERT INTO builtin_exercise VALUES ('leg-curl', '6b796e78-0000-8000-8000-000000000012', 'Leg curl', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('leg-curl', 'Hamstrings');
INSERT INTO builtin_exercise VALUES ('calf-raise', '6b796e78-0000-8000-8000-000000000013', 'Calf raise', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('calf-raise', 'Calves');
INSERT INTO builtin_exercise VALUES ('dumbbell-lunge', '6b796e78-0000-8000-8000-000000000014', 'Dumbbell lunge', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('dumbbell-lunge', 'Quadriceps');
INSERT INTO builtin_muscle VALUES ('dumbbell-lunge', 'Glutes');
INSERT INTO builtin_exercise VALUES ('lateral-raise', '6b796e78-0000-8000-8000-000000000015', 'Lateral raise', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('lateral-raise', 'Shoulders');
INSERT INTO builtin_exercise VALUES ('barbell-curl', '6b796e78-0000-8000-8000-000000000016', 'Barbell curl', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('barbell-curl', 'Biceps');
INSERT INTO builtin_exercise VALUES ('dumbbell-curl', '6b796e78-0000-8000-8000-000000000017', 'Dumbbell curl', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('dumbbell-curl', 'Biceps');
INSERT INTO builtin_exercise VALUES ('triceps-pushdown', '6b796e78-0000-8000-8000-000000000018', 'Triceps pushdown', 'weight-and-reps');
INSERT INTO builtin_muscle VALUES ('triceps-pushdown', 'Triceps');
INSERT INTO builtin_exercise VALUES ('pull-up', '6b796e78-0000-8000-8000-000000000019', 'Pull-up', 'bodyweight');
INSERT INTO builtin_muscle VALUES ('pull-up', 'Back');
INSERT INTO builtin_exercise VALUES ('chin-up', '6b796e78-0000-8000-8000-00000000001a', 'Chin-up', 'bodyweight');
INSERT INTO builtin_muscle VALUES ('chin-up', 'Back');
INSERT INTO builtin_muscle VALUES ('chin-up', 'Biceps');
INSERT INTO builtin_exercise VALUES ('push-up', '6b796e78-0000-8000-8000-00000000001b', 'Push-up', 'bodyweight');
INSERT INTO builtin_muscle VALUES ('push-up', 'Chest');
INSERT INTO builtin_muscle VALUES ('push-up', 'Triceps');
INSERT INTO builtin_exercise VALUES ('dip', '6b796e78-0000-8000-8000-00000000001c', 'Dip', 'bodyweight');
INSERT INTO builtin_muscle VALUES ('dip', 'Chest');
INSERT INTO builtin_muscle VALUES ('dip', 'Triceps');
INSERT INTO builtin_exercise VALUES ('inverted-row', '6b796e78-0000-8000-8000-00000000001d', 'Inverted row', 'bodyweight');
INSERT INTO builtin_muscle VALUES ('inverted-row', 'Back');
INSERT INTO builtin_exercise VALUES ('assisted-pull-up', '6b796e78-0000-8000-8000-00000000001e', 'Assisted pull-up', 'assisted-reps');
INSERT INTO builtin_muscle VALUES ('assisted-pull-up', 'Back');
INSERT INTO builtin_exercise VALUES ('assisted-dip', '6b796e78-0000-8000-8000-00000000001f', 'Assisted dip', 'assisted-reps');
INSERT INTO builtin_muscle VALUES ('assisted-dip', 'Chest');
INSERT INTO builtin_muscle VALUES ('assisted-dip', 'Triceps');
INSERT INTO builtin_exercise VALUES ('hanging-leg-raise', '6b796e78-0000-8000-8000-000000000020', 'Hanging leg raise', 'reps');
INSERT INTO builtin_muscle VALUES ('hanging-leg-raise', 'Core');
INSERT INTO builtin_exercise VALUES ('crunch', '6b796e78-0000-8000-8000-000000000021', 'Crunch', 'reps');
INSERT INTO builtin_muscle VALUES ('crunch', 'Core');
INSERT INTO builtin_exercise VALUES ('plank', '6b796e78-0000-8000-8000-000000000022', 'Plank', 'duration');
INSERT INTO builtin_muscle VALUES ('plank', 'Core');
INSERT INTO builtin_exercise VALUES ('dead-hang', '6b796e78-0000-8000-8000-000000000023', 'Dead hang', 'duration');
INSERT INTO builtin_muscle VALUES ('dead-hang', 'Forearms');
INSERT INTO builtin_exercise VALUES ('farmers-carry', '6b796e78-0000-8000-8000-000000000024', 'Farmer''s carry', 'weight-and-duration');
INSERT INTO builtin_muscle VALUES ('farmers-carry', 'Forearms');

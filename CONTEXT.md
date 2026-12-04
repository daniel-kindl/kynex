# Kynex domain language

These terms come from the approved Kynex v0.6 specification. The code uses the same names.

## Language

### Training

**Workout session**: One historical training occurrence. It has a session state, active periods and activities.
_Avoid_: workout log, training session

**Session state**: The lifecycle state of a workout session: draft, active, paused, completed or discarded.

**Open session**: A workout session that is active or paused. Kynex has at most one open session.

**Active time**: The sum of the periods in which a workout session was active. Paused time is not active time.

**Activity**: A strength exercise or a cardio block in a workout session.

**Exercise**: A catalog definition of a movement, for example a back squat.

**Set**: One recorded strength effort.

**Working set**: A set that counts toward training. It has a weight in kilograms and a number of repetitions.

**Acknowledged set**: A set that a durable local transaction committed. Kynex tells the user that the set is saved only after this commit.

**Routine**: A reusable definition of a workout. A workout session started from a routine is separate from it.

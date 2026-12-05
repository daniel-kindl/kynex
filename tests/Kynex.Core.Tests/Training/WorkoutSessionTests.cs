using System;
using System.Linq;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class WorkoutSessionTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ANewSessionIsADraftWithNoActiveTime()
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());

        Assert.Equal(WorkoutSessionState.Draft, session.State);
        Assert.Equal(TimeSpan.Zero, session.GetActiveDuration(T0));
    }

    [Fact]
    public void ADraftStartsAsActive()
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());

        SessionChange change = session.Start(T0);

        Assert.Equal(SessionChange.Applied, change);
        Assert.Equal(WorkoutSessionState.Active, session.State);
    }

    [Fact]
    public void PausedTimeIsNotActiveTime()
    {
        WorkoutSession session = StartedSession();

        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddMinutes(10)));
        Assert.Equal(SessionChange.Applied, session.Resume(T0.AddMinutes(15)));
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddMinutes(20)));

        Assert.Equal(TimeSpan.FromMinutes(15), session.GetActiveDuration(T0.AddMinutes(40)));
    }

    [Fact]
    public void ActiveTimeGrowsOnlyWhileTheSessionIsActive()
    {
        WorkoutSession session = StartedSession();
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddMinutes(5)));
        Assert.Equal(SessionChange.Applied, session.Resume(T0.AddMinutes(8)));

        Assert.Equal(TimeSpan.FromMinutes(9), session.GetActiveDuration(T0.AddMinutes(12)));
    }

    [Fact]
    public void ACompletedSessionKeepsItsActiveTime()
    {
        WorkoutSession session = StartedSession();
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddMinutes(30)));

        Assert.Equal(SessionChange.Applied, session.Complete(T0.AddMinutes(45)));

        Assert.Equal(WorkoutSessionState.Completed, session.State);
        Assert.Equal(TimeSpan.FromMinutes(30), session.GetActiveDuration(T0.AddHours(3)));
    }

    [Fact]
    public void AnActiveSessionCompletesAtTheGivenTime()
    {
        WorkoutSession session = StartedSession();

        Assert.Equal(SessionChange.Applied, session.Complete(T0.AddMinutes(50)));

        Assert.Equal(TimeSpan.FromMinutes(50), session.GetActiveDuration(T0.AddHours(3)));
    }

    [Theory]
    [InlineData(WorkoutSessionState.Draft)]
    [InlineData(WorkoutSessionState.Active)]
    [InlineData(WorkoutSessionState.Paused)]
    public void AnOpenSessionCanBeDiscarded(WorkoutSessionState state)
    {
        WorkoutSession session = SessionIn(state);

        Assert.Equal(SessionChange.Applied, session.Discard(T0.AddMinutes(20)));
        Assert.Equal(WorkoutSessionState.Discarded, session.State);
    }

    [Theory]
    [InlineData(WorkoutSessionState.Active)]
    [InlineData(WorkoutSessionState.Paused)]
    [InlineData(WorkoutSessionState.Completed)]
    [InlineData(WorkoutSessionState.Discarded)]
    public void OnlyADraftCanStart(WorkoutSessionState state)
    {
        WorkoutSession session = SessionIn(state);

        AssertRejected(session, state, () => session.Start(T0.AddMinutes(30)));
    }

    [Theory]
    [InlineData(WorkoutSessionState.Draft)]
    [InlineData(WorkoutSessionState.Paused)]
    [InlineData(WorkoutSessionState.Completed)]
    [InlineData(WorkoutSessionState.Discarded)]
    public void OnlyAnActiveSessionCanPause(WorkoutSessionState state)
    {
        WorkoutSession session = SessionIn(state);

        AssertRejected(session, state, () => session.Pause(T0.AddMinutes(30)));
    }

    [Theory]
    [InlineData(WorkoutSessionState.Draft)]
    [InlineData(WorkoutSessionState.Active)]
    [InlineData(WorkoutSessionState.Completed)]
    [InlineData(WorkoutSessionState.Discarded)]
    public void OnlyAPausedSessionCanResume(WorkoutSessionState state)
    {
        WorkoutSession session = SessionIn(state);

        AssertRejected(session, state, () => session.Resume(T0.AddMinutes(30)));
    }

    [Theory]
    [InlineData(WorkoutSessionState.Draft)]
    [InlineData(WorkoutSessionState.Completed)]
    [InlineData(WorkoutSessionState.Discarded)]
    public void OnlyAnActiveOrPausedSessionCanComplete(WorkoutSessionState state)
    {
        WorkoutSession session = SessionIn(state);

        AssertRejected(session, state, () => session.Complete(T0.AddMinutes(30)));
    }

    [Theory]
    [InlineData(WorkoutSessionState.Completed)]
    [InlineData(WorkoutSessionState.Discarded)]
    public void AFinishedSessionCannotBeDiscarded(WorkoutSessionState state)
    {
        WorkoutSession session = SessionIn(state);

        AssertRejected(session, state, () => session.Discard(T0.AddMinutes(30)));
    }

    [Fact]
    public void AnActiveSessionRecordsAWorkingSet()
    {
        WorkoutSession session = StartedSession();
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddActivity(activityId, Exercises.Custom("Back squat", MeasurementForm.WeightAndReps)));
        WorkingSet set = new(Guid.NewGuid(), Measurements.Lift(100.5m, 5), T0.AddMinutes(3));

        SessionChange change = session.RecordSet(activityId, set);

        Assert.Equal(SessionChange.Applied, change);
        SessionActivity activity = Assert.Single(session.Activities);
        Assert.Equal("Back squat", activity.ExerciseName);
        Assert.Equal(set, Assert.Single(activity.Sets));
    }

    [Theory]
    [InlineData(MeasurementForm.WeightAndReps, 60, 8, null)]
    [InlineData(MeasurementForm.Reps, null, 20, null)]
    [InlineData(MeasurementForm.AssistedReps, 25, 8, null)]
    [InlineData(MeasurementForm.Duration, null, null, 60)]
    [InlineData(MeasurementForm.WeightAndDuration, 32, null, 45)]
    [InlineData(MeasurementForm.Bodyweight, null, 12, null)]
    public void AnActivityRecordsASetInItsForm(MeasurementForm form, int? kilograms, int? repetitions, int? seconds)
    {
        WorkoutSession session = StartedSession();
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddActivity(activityId, Exercises.Custom("Exercise", form)));
        WorkingSet set = new(Guid.NewGuid(), Measurements.Of(form, kilograms, repetitions, seconds), T0.AddMinutes(3));

        SessionChange change = session.RecordSet(activityId, set);

        Assert.Equal(SessionChange.Applied, change);
        SessionActivity activity = Assert.Single(session.Activities);
        Assert.Equal(form, activity.Form);
        Assert.Equal(set, Assert.Single(activity.Sets));
    }

    [Fact]
    public void AnActivityCannotBeCreatedWithAnUndefinedForm()
    {
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => new SessionActivity(Guid.NewGuid(), Exercises.Snapshot("Squat", (MeasurementForm)99), []));
    }

    [Fact]
    public void AnActivityKeepsASnapshotOfItsExercise()
    {
        WorkoutSession session = StartedSession();
        ExerciseDefinition plank = BuiltInExercises.All.Single(static exercise => string.Equals(exercise.BuiltInKey, "plank", StringComparison.Ordinal));

        Assert.Equal(SessionChange.Applied, session.AddActivity(Guid.NewGuid(), plank));

        ExerciseSnapshot? snapshot = Assert.Single(session.Activities).Exercise;
        Assert.NotNull(snapshot);
        Assert.Equal(plank.Id, snapshot.ExerciseId);
        Assert.Equal("plank", snapshot.BuiltInKey);
        Assert.Equal("Plank", snapshot.Name);
        Assert.Equal(MeasurementForm.Duration, snapshot.Form);
    }

    [Fact]
    public void ASetInAnotherFormThanItsActivityIsRejected()
    {
        WorkoutSession session = StartedSession();
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddActivity(activityId, Exercises.Custom("Plank", MeasurementForm.Duration)));

        SessionChange change = session.RecordSet(activityId, new WorkingSet(Guid.NewGuid(), Measurements.Lift(60m, 8), T0.AddMinutes(3)));

        Assert.Equal(SessionChange.FormMismatch, change);
        Assert.Empty(Assert.Single(session.Activities).Sets);
    }

    [Theory]
    [InlineData(WorkoutSessionState.Draft)]
    [InlineData(WorkoutSessionState.Paused)]
    [InlineData(WorkoutSessionState.Completed)]
    [InlineData(WorkoutSessionState.Discarded)]
    public void OnlyAnActiveSessionRecordsASet(WorkoutSessionState state)
    {
        Guid activityId = Guid.NewGuid();
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.AddActivity(activityId, Exercises.Custom("Bench press", MeasurementForm.WeightAndReps)));
        MoveTo(session, state);

        SessionChange change = session.RecordSet(activityId, new WorkingSet(Guid.NewGuid(), Measurements.Lift(60m, 8), T0.AddMinutes(30)));

        Assert.Equal(SessionChange.InvalidState, change);
        Assert.Empty(session.Activities[0].Sets);
    }

    [Fact]
    public void ASetForAnUnknownActivityIsRejected()
    {
        WorkoutSession session = StartedSession();

        SessionChange change = session.RecordSet(Guid.NewGuid(), new WorkingSet(Guid.NewGuid(), Measurements.Lift(60m, 8), T0.AddMinutes(3)));

        Assert.Equal(SessionChange.UnknownActivity, change);
    }

    [Theory]
    [InlineData(WorkoutSessionState.Paused)]
    [InlineData(WorkoutSessionState.Completed)]
    [InlineData(WorkoutSessionState.Discarded)]
    public void OnlyADraftOrActiveSessionAddsAnActivity(WorkoutSessionState state)
    {
        WorkoutSession session = SessionIn(state);

        SessionChange change = session.AddActivity(Guid.NewGuid(), Exercises.Custom("Deadlift", MeasurementForm.WeightAndReps));

        Assert.Equal(SessionChange.InvalidState, change);
        Assert.Empty(session.Activities);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AnActivityWithoutAnExerciseNameIsRejected(string exerciseName)
    {
        WorkoutSession session = StartedSession();

        _ = Assert.Throws<ArgumentException>(() => session.AddActivity(Guid.NewGuid(), Exercises.Custom(exerciseName, MeasurementForm.WeightAndReps)));

        Assert.Empty(session.Activities);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void AnActivityCannotBeCreatedWithoutAnExerciseName(string exerciseName)
    {
        _ = Assert.Throws<ArgumentException>(() => new SessionActivity(Guid.NewGuid(), Exercises.Snapshot(exerciseName, MeasurementForm.WeightAndReps), []));
    }

    [Fact]
    public void ARestoredSessionKeepsItsStateTimeAndSets()
    {
        WorkoutSession original = StartedSession();
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, original.AddActivity(activityId, Exercises.Custom("Row", MeasurementForm.WeightAndReps)));
        Assert.Equal(SessionChange.Applied, original.RecordSet(activityId, new WorkingSet(Guid.NewGuid(), Measurements.Lift(40m, 10), T0.AddMinutes(2))));
        Assert.Equal(SessionChange.Applied, original.Pause(T0.AddMinutes(10)));

        WorkoutSession restored = WorkoutSession.Restore(
            original.Id, original.State, original.ActivePeriods, original.Activities);

        Assert.Equal(WorkoutSessionState.Paused, restored.State);
        Assert.Equal(TimeSpan.FromMinutes(10), restored.GetActiveDuration(T0.AddHours(1)));
        Assert.Equal(original.Activities[0].Sets, restored.Activities[0].Sets);
        Assert.Equal(SessionChange.Applied, restored.Resume(T0.AddMinutes(12)));
    }

    [Fact]
    public void AnActivityWithAnExistingIdIsRejected()
    {
        WorkoutSession session = StartedSession();
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddActivity(activityId, Exercises.Custom("Squat", MeasurementForm.WeightAndReps)));

        SessionChange change = session.AddActivity(activityId, Exercises.Custom("Lunge", MeasurementForm.WeightAndReps));

        Assert.Equal(SessionChange.DuplicateIdentifier, change);
        Assert.Equal("Squat", Assert.Single(session.Activities).ExerciseName);
    }

    [Fact]
    public void ASetWithAnExistingIdIsRejectedInAnyActivity()
    {
        WorkoutSession session = StartedSession();
        Guid firstId = Guid.NewGuid();
        Guid secondId = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddActivity(firstId, Exercises.Custom("Squat", MeasurementForm.WeightAndReps)));
        Assert.Equal(SessionChange.Applied, session.AddActivity(secondId, Exercises.Custom("Press", MeasurementForm.WeightAndReps)));
        WorkingSet set = new(Guid.NewGuid(), Measurements.Lift(100m, 5), T0.AddMinutes(2));
        Assert.Equal(SessionChange.Applied, session.RecordSet(firstId, set));

        Assert.Equal(SessionChange.DuplicateIdentifier, session.RecordSet(firstId, set));
        Assert.Equal(SessionChange.DuplicateIdentifier, session.RecordSet(secondId, set with { Measurement = Measurements.Lift(40m, 5) }));

        _ = Assert.Single(session.Activities[0].Sets);
        Assert.Empty(session.Activities[1].Sets);
    }

    [Theory]
    [InlineData(WorkoutSessionState.Draft, true, false)]
    [InlineData(WorkoutSessionState.Active, false, false)]
    [InlineData(WorkoutSessionState.Active, true, false)]
    [InlineData(WorkoutSessionState.Paused, true, true)]
    [InlineData(WorkoutSessionState.Completed, true, true)]
    [InlineData(WorkoutSessionState.Discarded, true, true)]
    public void RestoreRejectsAStateThatDoesNotMatchTheActivePeriods(WorkoutSessionState state, bool hasPeriod, bool periodIsOpen)
    {
        ActivePeriod[] periods = hasPeriod ? [new ActivePeriod(T0, periodIsOpen ? null : T0.AddMinutes(5))] : [];

        _ = Assert.Throws<System.IO.InvalidDataException>(() => WorkoutSession.Restore(Guid.NewGuid(), state, periods, []));
    }

    [Fact]
    public void RestoreRejectsAPausedSessionWithoutAnActivePeriod()
    {
        _ = Assert.Throws<System.IO.InvalidDataException>(() => WorkoutSession.Restore(
            Guid.NewGuid(), WorkoutSessionState.Paused, [], []));
    }

    [Fact]
    public void RestoreRejectsAnActiveSessionWithAnEarlierOpenPeriod()
    {
        ActivePeriod[] periods = [new ActivePeriod(T0, End: null), new ActivePeriod(T0.AddMinutes(10), End: null)];

        _ = Assert.Throws<System.IO.InvalidDataException>(() => WorkoutSession.Restore(
            Guid.NewGuid(), WorkoutSessionState.Active, periods, []));
    }

    [Fact]
    public void RestoreRejectsAnActiveSessionWhoseLastPeriodIsClosed()
    {
        ActivePeriod[] periods = [new ActivePeriod(T0, End: null), new ActivePeriod(T0.AddMinutes(10), T0.AddMinutes(20))];

        _ = Assert.Throws<System.IO.InvalidDataException>(() => WorkoutSession.Restore(
            Guid.NewGuid(), WorkoutSessionState.Active, periods, []));
    }

    [Fact]
    public void RestoreRejectsARepeatedActivityId()
    {
        Guid activityId = Guid.NewGuid();
        SessionActivity first = new(activityId, Exercises.Snapshot("Squat", MeasurementForm.WeightAndReps), []);
        SessionActivity second = new(activityId, Exercises.Snapshot("Press", MeasurementForm.WeightAndReps), []);

        _ = Assert.Throws<System.IO.InvalidDataException>(() => WorkoutSession.Restore(
            Guid.NewGuid(), WorkoutSessionState.Draft, [], [first, second]));
    }

    [Fact]
    public void RestoreRejectsARepeatedId()
    {
        Guid setId = Guid.NewGuid();
        SessionActivity first = new(Guid.NewGuid(), Exercises.Snapshot("Squat", MeasurementForm.WeightAndReps), [new WorkingSet(setId, Measurements.Lift(100m, 5), T0)]);
        SessionActivity second = new(Guid.NewGuid(), Exercises.Snapshot("Press", MeasurementForm.WeightAndReps), [new WorkingSet(setId, Measurements.Lift(40m, 5), T0)]);

        _ = Assert.Throws<System.IO.InvalidDataException>(() => WorkoutSession.Restore(
            Guid.NewGuid(), WorkoutSessionState.Paused, [new ActivePeriod(T0, T0.AddMinutes(5))], [first, second]));
    }

    private static WorkoutSession StartedSession()
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.Start(T0));
        return session;
    }

    private static WorkoutSession SessionIn(WorkoutSessionState state)
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        MoveTo(session, state);
        return session;
    }

    private static void MoveTo(WorkoutSession session, WorkoutSessionState state)
    {
        if (state == WorkoutSessionState.Draft)
        {
            return;
        }

        Assert.Equal(SessionChange.Applied, session.Start(T0));
        SessionChange change = state switch
        {
            WorkoutSessionState.Paused => session.Pause(T0.AddMinutes(10)),
            WorkoutSessionState.Completed => session.Complete(T0.AddMinutes(10)),
            WorkoutSessionState.Discarded => session.Discard(T0.AddMinutes(10)),
            WorkoutSessionState.Draft or WorkoutSessionState.Active => SessionChange.Applied,
            _ => throw new ArgumentOutOfRangeException(nameof(state)),
        };
        Assert.Equal(SessionChange.Applied, change);
        Assert.Equal(state, session.State);
    }

    private static void AssertRejected(WorkoutSession session, WorkoutSessionState state, Func<SessionChange> change)
    {
        TimeSpan before = session.GetActiveDuration(T0.AddHours(1));

        Assert.Equal(SessionChange.InvalidState, change());
        Assert.Equal(state, session.State);
        Assert.Equal(before, session.GetActiveDuration(T0.AddHours(1)));
    }
}

using System;
using System.Linq;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class WorkoutSessionEditTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 4, 18, 0, 0, TimeSpan.Zero);

    [Theory]
    [InlineData(WorkoutSessionState.Draft)]
    [InlineData(WorkoutSessionState.Active)]
    public void ADraftOrActiveSessionRemovesAnActivity(WorkoutSessionState state)
    {
        (WorkoutSession session, Guid[] ids) = SessionWithActivities(state, 3);

        SessionChange change = session.RemoveActivity(ids[1]);

        Assert.Equal(SessionChange.Applied, change);
        Assert.Equal([ids[0], ids[2]], session.Activities.Select(static activity => activity.Id));
    }

    [Fact]
    public void ARemovedActivityTakesItsSetsWithIt()
    {
        (WorkoutSession session, Guid[] ids) = SessionWithActivities(WorkoutSessionState.Active, 2);
        Guid setId = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.RecordSet(ids[0], new WorkingSet(setId, Measurements.Lift(60m, 8), T0.AddMinutes(1))));

        Assert.Equal(SessionChange.Applied, session.RemoveActivity(ids[0]));

        Assert.DoesNotContain(session.Activities, activity => activity.Sets.Any(set => set.Id == setId));
        Assert.Equal(SessionChange.Applied, session.AddActivity(ids[0], Exercises.Custom("Row", MeasurementForm.WeightAndReps)));
        Assert.Equal(SessionChange.Applied, session.RecordSet(ids[0], new WorkingSet(setId, Measurements.Lift(60m, 8), T0.AddMinutes(2))));
    }

    [Theory]
    [InlineData(WorkoutSessionState.Paused)]
    [InlineData(WorkoutSessionState.Completed)]
    [InlineData(WorkoutSessionState.Discarded)]
    public void OnlyADraftOrActiveSessionRemovesAnActivity(WorkoutSessionState state)
    {
        (WorkoutSession session, Guid[] ids) = SessionWithActivities(state, 2);

        SessionChange change = session.RemoveActivity(ids[0]);

        Assert.Equal(SessionChange.InvalidState, change);
        Assert.Equal(ids, session.Activities.Select(static activity => activity.Id));
    }

    [Fact]
    public void RemovingAnUnknownActivityIsRejected()
    {
        (WorkoutSession session, Guid[] ids) = SessionWithActivities(WorkoutSessionState.Active, 2);

        SessionChange change = session.RemoveActivity(Guid.NewGuid());

        Assert.Equal(SessionChange.UnknownActivity, change);
        Assert.Equal(ids, session.Activities.Select(static activity => activity.Id));
    }

    [Theory]
    [InlineData(2, 0, new[] { 2, 0, 1 })]
    [InlineData(0, 1, new[] { 1, 0, 2 })]
    [InlineData(0, 2, new[] { 1, 2, 0 })]
    [InlineData(1, 1, new[] { 0, 1, 2 })]
    public void AnActivityMovesToTheGivenPosition(int from, int to, int[] expected)
    {
        (WorkoutSession session, Guid[] ids) = SessionWithActivities(WorkoutSessionState.Active, 3);

        SessionChange change = session.MoveActivity(ids[from], to);

        Assert.Equal(SessionChange.Applied, change);
        Assert.Equal(expected.Select(index => ids[index]), session.Activities.Select(static activity => activity.Id));
    }

    [Fact]
    public void ADraftSessionMovesAnActivity()
    {
        (WorkoutSession session, Guid[] ids) = SessionWithActivities(WorkoutSessionState.Draft, 2);

        Assert.Equal(SessionChange.Applied, session.MoveActivity(ids[1], 0));

        Assert.Equal([ids[1], ids[0]], session.Activities.Select(static activity => activity.Id));
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void AMoveOutsideTheActivitiesIsRejected(int position)
    {
        (WorkoutSession session, Guid[] ids) = SessionWithActivities(WorkoutSessionState.Active, 3);

        SessionChange change = session.MoveActivity(ids[0], position);

        Assert.Equal(SessionChange.InvalidPosition, change);
        Assert.Equal(ids, session.Activities.Select(static activity => activity.Id));
    }

    [Fact]
    public void MovingAnUnknownActivityIsRejected()
    {
        (WorkoutSession session, Guid[] ids) = SessionWithActivities(WorkoutSessionState.Active, 2);

        Assert.Equal(SessionChange.UnknownActivity, session.MoveActivity(Guid.NewGuid(), 0));
        Assert.Equal(ids, session.Activities.Select(static activity => activity.Id));
    }

    [Theory]
    [InlineData(WorkoutSessionState.Paused)]
    [InlineData(WorkoutSessionState.Completed)]
    [InlineData(WorkoutSessionState.Discarded)]
    public void OnlyADraftOrActiveSessionMovesAnActivity(WorkoutSessionState state)
    {
        (WorkoutSession session, Guid[] ids) = SessionWithActivities(state, 2);

        SessionChange change = session.MoveActivity(ids[1], 0);

        Assert.Equal(SessionChange.InvalidState, change);
        Assert.Equal(ids, session.Activities.Select(static activity => activity.Id));
    }

    [Fact]
    public void ACorrectedSetTakesTheNewValuesAndKeepsItsIdentityAndTime()
    {
        (WorkoutSession session, Guid activityId, Guid[] setIds) = ActiveSessionWithSets(2);

        SessionChange change = session.CorrectSet(setIds[0], Measurements.Lift(105m, 3));

        Assert.Equal(SessionChange.Applied, change);
        WorkingSet corrected = session.Activities.Single(activity => activity.Id == activityId).Sets[0];
        Assert.Equal(setIds[0], corrected.Id);
        Assert.Equal(T0.AddMinutes(1), corrected.CompletedAt);
        Assert.Equal(Measurements.Lift(105m, 3), corrected.Measurement);
        Assert.Equal(Measurements.Lift(102.5m, 5), session.Activities.Single().Sets[1].Measurement);
    }

    [Fact]
    public void ACorrectionInAnotherFormIsRejected()
    {
        (WorkoutSession session, _, Guid[] setIds) = ActiveSessionWithSets(1);

        SessionChange change = session.CorrectSet(setIds[0], Measurements.Of(MeasurementForm.Reps, kilograms: null, repetitions: 10, seconds: null));

        Assert.Equal(SessionChange.FormMismatch, change);
        Assert.Equal(Measurements.Lift(100m, 5), session.Activities.Single().Sets[0].Measurement);
    }

    [Fact]
    public void ARemovedSetIsGoneAndTheOtherSetsKeepTheirOrder()
    {
        (WorkoutSession session, _, Guid[] setIds) = ActiveSessionWithSets(3);

        SessionChange change = session.RemoveSet(setIds[1]);

        Assert.Equal(SessionChange.Applied, change);
        Assert.Equal([setIds[0], setIds[2]], session.Activities.Single().Sets.Select(static set => set.Id));
    }

    [Fact]
    public void AnUnknownSetIsRejected()
    {
        (WorkoutSession session, _, Guid[] setIds) = ActiveSessionWithSets(1);

        Assert.Equal(SessionChange.UnknownSet, session.CorrectSet(Guid.NewGuid(), Measurements.Lift(50m, 5)));
        Assert.Equal(SessionChange.UnknownSet, session.RemoveSet(Guid.NewGuid()));
        Assert.Equal(setIds, session.Activities.Single().Sets.Select(static set => set.Id));
    }

    [Theory]
    [InlineData(WorkoutSessionState.Paused)]
    [InlineData(WorkoutSessionState.Completed)]
    [InlineData(WorkoutSessionState.Discarded)]
    public void OnlyAnActiveSessionCorrectsOrRemovesASet(WorkoutSessionState state)
    {
        (WorkoutSession session, _, Guid[] setIds) = ActiveSessionWithSets(1);
        SessionChange move = state switch
        {
            WorkoutSessionState.Paused => session.Pause(T0.AddMinutes(10)),
            WorkoutSessionState.Completed => session.Complete(T0.AddMinutes(10)),
            WorkoutSessionState.Discarded => session.Discard(T0.AddMinutes(10)),
            WorkoutSessionState.Draft or WorkoutSessionState.Active => throw new ArgumentOutOfRangeException(nameof(state)),
            _ => throw new ArgumentOutOfRangeException(nameof(state)),
        };
        Assert.Equal(SessionChange.Applied, move);

        Assert.Equal(SessionChange.InvalidState, session.CorrectSet(setIds[0], Measurements.Lift(50m, 5)));
        Assert.Equal(SessionChange.InvalidState, session.RemoveSet(setIds[0]));
        Assert.Equal(Measurements.Lift(100m, 5), session.Activities.Single().Sets.Single().Measurement);
    }

    [Theory]
    [InlineData(WorkoutSessionState.Draft)]
    [InlineData(WorkoutSessionState.Active)]
    public void AnActivityWithTargetsHasItsTargetsAndNoSets(WorkoutSessionState state)
    {
        (WorkoutSession session, _) = SessionWithActivities(state, 0);
        ExerciseSnapshot exercise = Exercises.Snapshot("Bench press", MeasurementForm.WeightAndReps);
        Guid activityId = Guid.NewGuid();

        SessionChange change = session.AddActivity(activityId, exercise, [Measurements.Lift(80m, 8), Measurements.Lift(85m, 5)]);

        Assert.Equal(SessionChange.Applied, change);
        SessionActivity activity = Assert.Single(session.Activities);
        Assert.Equal(activityId, activity.Id);
        Assert.Equal(exercise, activity.Exercise);
        Assert.Equal([Measurements.Lift(80m, 8), Measurements.Lift(85m, 5)], activity.Targets);
        Assert.Empty(activity.Sets);
    }

    [Fact]
    public void AnActivityWithTargetsWithATargetInAnotherFormIsRejected()
    {
        (WorkoutSession session, _) = SessionWithActivities(WorkoutSessionState.Active, 0);
        SetMeasurement reps = Measurements.Of(MeasurementForm.Reps, kilograms: null, repetitions: 10, seconds: null);

        SessionChange change = session.AddActivity(Guid.NewGuid(), Exercises.Snapshot("Bench press", MeasurementForm.WeightAndReps), [reps]);

        Assert.Equal(SessionChange.FormMismatch, change);
        Assert.Empty(session.Activities);
    }

    [Fact]
    public void AnActivityWithTargetsWithAnExistingIdIsRejected()
    {
        (WorkoutSession session, Guid[] ids) = SessionWithActivities(WorkoutSessionState.Active, 1);

        SessionChange change = session.AddActivity(ids[0], Exercises.Snapshot("Bench press", MeasurementForm.WeightAndReps), []);

        Assert.Equal(SessionChange.DuplicateIdentifier, change);
        _ = Assert.Single(session.Activities);
    }

    [Theory]
    [InlineData(WorkoutSessionState.Paused)]
    [InlineData(WorkoutSessionState.Completed)]
    [InlineData(WorkoutSessionState.Discarded)]
    public void OnlyADraftOrActiveSessionAddsAnActivityWithTargets(WorkoutSessionState state)
    {
        (WorkoutSession session, _) = SessionWithActivities(state, 0);

        SessionChange change = session.AddActivity(Guid.NewGuid(), Exercises.Snapshot("Bench press", MeasurementForm.WeightAndReps), []);

        Assert.Equal(SessionChange.InvalidState, change);
        Assert.Empty(session.Activities);
    }

    [Fact]
    public void ASetMayDifferFromTheTargetAndTheTargetStays()
    {
        (WorkoutSession session, _) = SessionWithActivities(WorkoutSessionState.Active, 0);
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddActivity(activityId, Exercises.Snapshot("Bench press", MeasurementForm.WeightAndReps), [Measurements.Lift(80m, 8)]));

        SessionChange change = session.RecordSet(activityId, new WorkingSet(Guid.NewGuid(), Measurements.Lift(77.5m, 10), T0.AddMinutes(2)));

        Assert.Equal(SessionChange.Applied, change);
        SessionActivity activity = session.Activities.Single();
        Assert.Equal(Measurements.Lift(77.5m, 10), activity.Sets.Single().Measurement);
        Assert.Equal([Measurements.Lift(80m, 8)], activity.Targets);
    }

    [Fact]
    public void ARestoredSessionKeepsTheTargetsOfItsActivities()
    {
        SessionActivity activity = new(Guid.NewGuid(), Exercises.Snapshot("Squat", MeasurementForm.WeightAndReps), [], [Measurements.Lift(100m, 5)]);

        WorkoutSession session = WorkoutSession.Restore(Guid.NewGuid(), WorkoutSessionState.Draft, [], [activity]);

        Assert.Equal([Measurements.Lift(100m, 5)], session.Activities.Single().Targets);
    }

    [Fact]
    public void AnActivityRejectsATargetInAnotherForm()
    {
        _ = Assert.Throws<ArgumentException>(() => new SessionActivity(
            Guid.NewGuid(),
            Exercises.Snapshot("Squat", MeasurementForm.WeightAndReps),
            [],
            [Measurements.Of(MeasurementForm.Reps, kilograms: null, repetitions: 10, seconds: null)]));
    }

    private static (WorkoutSession Session, Guid ActivityId, Guid[] SetIds) ActiveSessionWithSets(int count)
    {
        (WorkoutSession session, Guid[] activityIds) = SessionWithActivities(WorkoutSessionState.Active, 1);
        decimal[] weights = [100m, 102.5m, 105m];
        Guid[] setIds = [.. Enumerable.Range(0, count).Select(static _ => Guid.NewGuid())];
        for (int index = 0; index < count; index++)
        {
            WorkingSet set = new(setIds[index], Measurements.Lift(weights[index], 5), T0.AddMinutes(index + 1));
            Assert.Equal(SessionChange.Applied, session.RecordSet(activityIds[0], set));
        }

        return (session, activityIds[0], setIds);
    }

    private static (WorkoutSession Session, Guid[] ActivityIds) SessionWithActivities(WorkoutSessionState state, int count)
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Guid[] ids = [.. Enumerable.Range(0, count).Select(static _ => Guid.NewGuid())];
        foreach (Guid id in ids)
        {
            Assert.Equal(SessionChange.Applied, session.AddActivity(id, Exercises.Custom("Squat", MeasurementForm.WeightAndReps)));
        }

        if (state != WorkoutSessionState.Draft)
        {
            Assert.Equal(SessionChange.Applied, session.Start(T0));
        }

        SessionChange change = state switch
        {
            WorkoutSessionState.Paused => session.Pause(T0.AddMinutes(10)),
            WorkoutSessionState.Completed => session.Complete(T0.AddMinutes(10)),
            WorkoutSessionState.Discarded => session.Discard(T0.AddMinutes(10)),
            WorkoutSessionState.Draft or WorkoutSessionState.Active => SessionChange.Applied,
            _ => throw new ArgumentOutOfRangeException(nameof(state)),
        };
        Assert.Equal(SessionChange.Applied, change);
        return (session, ids);
    }
}

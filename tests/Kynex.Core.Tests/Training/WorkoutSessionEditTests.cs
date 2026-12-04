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

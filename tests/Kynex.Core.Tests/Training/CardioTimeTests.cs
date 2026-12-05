using System;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class CardioTimeTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ACardioActivityThatHasNotStartedHasNoTime()
    {
        (WorkoutSession session, Guid bike) = ActiveSessionWithCardio();

        Assert.Null(Assert.Single(session.Activities).CardioPeriod);
        Assert.Null(session.GetCardioElapsed(bike, T0.AddMinutes(10)));
        Assert.Null(session.GetCardioActiveDuration(bike, T0.AddMinutes(10)));
    }

    [Fact]
    public void ARunningCardioActivityCountsFromItsOwnStart()
    {
        (WorkoutSession session, Guid bike) = ActiveSessionWithCardio();

        Assert.Equal(SessionChange.Applied, session.StartCardio(bike, T0.AddMinutes(5)));

        Assert.Equal(new ActivePeriod(T0.AddMinutes(5), End: null), Assert.Single(session.Activities).CardioPeriod);
        Assert.Equal(TimeSpan.FromMinutes(20), session.GetCardioElapsed(bike, T0.AddMinutes(25)));
        Assert.Equal(TimeSpan.FromMinutes(20), session.GetCardioActiveDuration(bike, T0.AddMinutes(25)));
    }

    [Fact]
    public void ASessionPauseCountsAsElapsedButNotAsActiveCardioTime()
    {
        (WorkoutSession session, Guid bike) = ActiveSessionWithCardio();
        Assert.Equal(SessionChange.Applied, session.StartCardio(bike, T0));
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddMinutes(10)));
        Assert.Equal(SessionChange.Applied, session.Resume(T0.AddMinutes(13)));

        Assert.Equal(TimeSpan.FromMinutes(20), session.GetCardioElapsed(bike, T0.AddMinutes(20)));
        Assert.Equal(TimeSpan.FromMinutes(17), session.GetCardioActiveDuration(bike, T0.AddMinutes(20)));
    }

    [Fact]
    public void APausedSessionFreezesTheActiveCardioTime()
    {
        (WorkoutSession session, Guid bike) = ActiveSessionWithCardio();
        Assert.Equal(SessionChange.Applied, session.StartCardio(bike, T0));
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddMinutes(10)));

        Assert.Equal(TimeSpan.FromMinutes(10), session.GetCardioActiveDuration(bike, T0.AddMinutes(11)));
        Assert.Equal(TimeSpan.FromMinutes(10), session.GetCardioActiveDuration(bike, T0.AddHours(3)));
    }

    [Fact]
    public void AStoppedCardioActivityKeepsItsTimes()
    {
        (WorkoutSession session, Guid bike) = ActiveSessionWithCardio();
        Assert.Equal(SessionChange.Applied, session.StartCardio(bike, T0.AddMinutes(2)));

        Assert.Equal(SessionChange.Applied, session.StopCardio(bike, T0.AddMinutes(32)));

        Assert.Equal(new ActivePeriod(T0.AddMinutes(2), T0.AddMinutes(32)), Assert.Single(session.Activities).CardioPeriod);
        Assert.Equal(TimeSpan.FromMinutes(30), session.GetCardioElapsed(bike, T0.AddHours(2)));
        Assert.Equal(TimeSpan.FromMinutes(30), session.GetCardioActiveDuration(bike, T0.AddHours(2)));
    }

    [Fact]
    public void ACompletedSessionStopsARunningCardioActivity()
    {
        (WorkoutSession session, Guid bike) = ActiveSessionWithCardio();
        Assert.Equal(SessionChange.Applied, session.StartCardio(bike, T0));

        Assert.Equal(SessionChange.Applied, session.Complete(T0.AddMinutes(40)));

        Assert.Equal(new ActivePeriod(T0, T0.AddMinutes(40)), Assert.Single(session.Activities).CardioPeriod);
        Assert.Equal(TimeSpan.FromMinutes(40), session.GetCardioElapsed(bike, T0.AddDays(1)));
    }

    [Fact]
    public void ACompletedPausedSessionStopsTheCardioActivityAtTheCompletion()
    {
        (WorkoutSession session, Guid bike) = ActiveSessionWithCardio();
        Assert.Equal(SessionChange.Applied, session.StartCardio(bike, T0));
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddMinutes(10)));

        Assert.Equal(SessionChange.Applied, session.Complete(T0.AddMinutes(15)));

        Assert.Equal(TimeSpan.FromMinutes(15), session.GetCardioElapsed(bike, T0.AddDays(1)));
        Assert.Equal(TimeSpan.FromMinutes(10), session.GetCardioActiveDuration(bike, T0.AddDays(1)));
    }

    [Fact]
    public void AClockBeforeTheCardioStartGivesZeroAndNotANegativeTime()
    {
        (WorkoutSession session, Guid bike) = ActiveSessionWithCardio();
        Assert.Equal(SessionChange.Applied, session.StartCardio(bike, T0.AddMinutes(10)));

        Assert.Equal(TimeSpan.Zero, session.GetCardioElapsed(bike, T0.AddMinutes(4)));
        Assert.Equal(TimeSpan.Zero, session.GetCardioActiveDuration(bike, T0.AddMinutes(4)));
    }

    [Fact]
    public void ACardioActivityStartsOnlyOnce()
    {
        (WorkoutSession session, Guid bike) = ActiveSessionWithCardio();
        Assert.Equal(SessionChange.Applied, session.StartCardio(bike, T0));
        Assert.Equal(SessionChange.Applied, session.StopCardio(bike, T0.AddMinutes(5)));

        Assert.Equal(SessionChange.InvalidActivityState, session.StartCardio(bike, T0.AddMinutes(6)));
        Assert.Equal(SessionChange.InvalidActivityState, session.StopCardio(bike, T0.AddMinutes(7)));
        Assert.Equal(new ActivePeriod(T0, T0.AddMinutes(5)), Assert.Single(session.Activities).CardioPeriod);
    }

    [Fact]
    public void ACardioActivityThatHasNotStartedCannotStop()
    {
        (WorkoutSession session, Guid bike) = ActiveSessionWithCardio();

        Assert.Equal(SessionChange.InvalidActivityState, session.StopCardio(bike, T0.AddMinutes(5)));
        Assert.Null(Assert.Single(session.Activities).CardioPeriod);
    }

    [Fact]
    public void AStopBeforeTheStartIsRejected()
    {
        (WorkoutSession session, Guid bike) = ActiveSessionWithCardio();
        Assert.Equal(SessionChange.Applied, session.StartCardio(bike, T0.AddMinutes(10)));

        Assert.Equal(SessionChange.InvalidActivityState, session.StopCardio(bike, T0.AddMinutes(9)));
        Assert.Equal(new ActivePeriod(T0.AddMinutes(10), End: null), Assert.Single(session.Activities).CardioPeriod);
    }

    [Fact]
    public void OnlyAnActiveSessionStartsCardioButAPausedSessionStopsIt()
    {
        (WorkoutSession session, Guid bike) = ActiveSessionWithCardio();
        Guid run = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddCardioActivity(run, CardioType.Running));
        Assert.Equal(SessionChange.Applied, session.StartCardio(bike, T0));
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddMinutes(10)));

        Assert.Equal(SessionChange.InvalidState, session.StartCardio(run, T0.AddMinutes(11)));
        Assert.Equal(SessionChange.Applied, session.StopCardio(bike, T0.AddMinutes(12)));
    }

    [Fact]
    public void AStrengthActivityOrAnUnknownActivityHasNoCardioTime()
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.Start(T0));
        Guid squat = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddActivity(squat, Exercises.Custom("Squat", MeasurementForm.WeightAndReps)));

        Assert.Equal(SessionChange.FormMismatch, session.StartCardio(squat, T0));
        Assert.Equal(SessionChange.FormMismatch, session.StopCardio(squat, T0));
        Assert.Equal(SessionChange.UnknownActivity, session.StartCardio(Guid.NewGuid(), T0));
        Assert.Null(session.GetCardioElapsed(squat, T0.AddMinutes(1)));
        Assert.Null(session.GetCardioActiveDuration(Guid.NewGuid(), T0.AddMinutes(1)));
    }

    [Fact]
    public void ARestoredSessionKeepsTheCardioTimes()
    {
        Guid bike = Guid.NewGuid();
        SessionActivity cardio = new(bike, new CardioEntry(CardioType.IndoorCycling, distance: null, resistance: null), new ActivePeriod(T0.AddMinutes(1), End: null));

        WorkoutSession session = WorkoutSession.Restore(Guid.NewGuid(), WorkoutSessionState.Active, [new ActivePeriod(T0, End: null)], [cardio]);

        Assert.Equal(TimeSpan.FromMinutes(9), session.GetCardioActiveDuration(bike, T0.AddMinutes(10)));
    }

    [Fact]
    public void ARestoredCardioPeriodThatEndsBeforeItStartsIsRejected()
    {
        SessionActivity cardio = new(Guid.NewGuid(), new CardioEntry(CardioType.Running, distance: null, resistance: null), new ActivePeriod(T0.AddMinutes(5), T0));

        _ = Assert.Throws<System.IO.InvalidDataException>(() => WorkoutSession.Restore(
            Guid.NewGuid(), WorkoutSessionState.Completed, [new ActivePeriod(T0, T0.AddMinutes(30))], [cardio]));
    }

    private static (WorkoutSession Session, Guid ActivityId) ActiveSessionWithCardio()
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.Start(T0));
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddCardioActivity(activityId, CardioType.IndoorCycling));
        return (session, activityId);
    }
}

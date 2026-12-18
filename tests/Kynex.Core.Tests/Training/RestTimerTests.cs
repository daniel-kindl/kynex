using System;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class RestTimerTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);
    private static readonly TimeSpan Ninety = TimeSpan.FromSeconds(90);

    [Fact]
    public void ASessionWithoutARestHasNoRemainingTime()
    {
        (WorkoutSession session, _) = ActiveSessionWithSquat();

        Assert.Null(session.Rest);
        Assert.Null(session.GetRestRemaining(T0.AddMinutes(1)));
    }

    [Fact]
    public void ARestCountsDownFromItsDuration()
    {
        (WorkoutSession session, Guid squat) = ActiveSessionWithSquat();

        Assert.Equal(SessionChange.Applied, session.StartRest(squat, T0.AddMinutes(1), Ninety));

        Assert.Equal(new RestTimer(squat, T0.AddMinutes(1), Ninety), session.Rest);
        Assert.Equal(Ninety, session.GetRestRemaining(T0.AddMinutes(1)));
        Assert.Equal(TimeSpan.FromSeconds(60), session.GetRestRemaining(T0.AddMinutes(1).AddSeconds(30)));
    }

    [Fact]
    public void AFinishedRestShowsZeroAndNeverANegativeTime()
    {
        (WorkoutSession session, Guid squat) = ActiveSessionWithSquat();
        Assert.Equal(SessionChange.Applied, session.StartRest(squat, T0, Ninety));

        Assert.Equal(TimeSpan.Zero, session.GetRestRemaining(T0.AddSeconds(90)));
        Assert.Equal(TimeSpan.Zero, session.GetRestRemaining(T0.AddHours(2)));
    }

    [Fact]
    public void APauseFreezesTheRestAndAResumeContinuesIt()
    {
        (WorkoutSession session, Guid squat) = ActiveSessionWithSquat();
        Assert.Equal(SessionChange.Applied, session.StartRest(squat, T0, Ninety));
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddSeconds(30)));

        Assert.Equal(TimeSpan.FromSeconds(60), session.GetRestRemaining(T0.AddSeconds(31)));
        Assert.Equal(TimeSpan.FromSeconds(60), session.GetRestRemaining(T0.AddMinutes(20)));

        Assert.Equal(SessionChange.Applied, session.Resume(T0.AddMinutes(20)));
        Assert.Equal(TimeSpan.FromSeconds(50), session.GetRestRemaining(T0.AddMinutes(20).AddSeconds(10)));
    }

    [Fact]
    public void AClockBeforeTheRestStartGivesTheFullDurationAndNotMore()
    {
        (WorkoutSession session, Guid squat) = ActiveSessionWithSquat();
        Assert.Equal(SessionChange.Applied, session.StartRest(squat, T0.AddMinutes(5), Ninety));

        Assert.Equal(Ninety, session.GetRestRemaining(T0.AddMinutes(2)));
    }

    [Fact]
    public void AnAdjustmentChangesOnlyTheCurrentRest()
    {
        (WorkoutSession session, Guid squat) = ActiveSessionWithSquat();
        Assert.Equal(SessionChange.Applied, session.StartRest(squat, T0, Ninety));

        Assert.Equal(SessionChange.Applied, session.AdjustRest(TimeSpan.FromSeconds(15)));
        Assert.Equal(TimeSpan.FromSeconds(105), session.GetRestRemaining(T0));
        Assert.Equal(SessionChange.Applied, session.AdjustRest(TimeSpan.FromSeconds(-30)));
        Assert.Equal(TimeSpan.FromSeconds(75), session.GetRestRemaining(T0));

        Assert.Equal(SessionChange.Applied, session.StartRest(squat, T0.AddMinutes(3), Ninety));
        Assert.Equal(Ninety, session.GetRestRemaining(T0.AddMinutes(3)));
    }

    [Fact]
    public void AnAdjustmentBelowZeroEndsTheCountdownAtZero()
    {
        (WorkoutSession session, Guid squat) = ActiveSessionWithSquat();
        Assert.Equal(SessionChange.Applied, session.StartRest(squat, T0, Ninety));

        Assert.Equal(SessionChange.Applied, session.AdjustRest(TimeSpan.FromMinutes(-5)));

        Assert.Equal(TimeSpan.Zero, session.Rest!.Duration);
        Assert.Equal(TimeSpan.Zero, session.GetRestRemaining(T0));
    }

    [Fact]
    public void APausedSessionAcceptsAnAdjustment()
    {
        (WorkoutSession session, Guid squat) = ActiveSessionWithSquat();
        Assert.Equal(SessionChange.Applied, session.StartRest(squat, T0, Ninety));
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddSeconds(10)));

        Assert.Equal(SessionChange.Applied, session.AdjustRest(TimeSpan.FromSeconds(30)));

        Assert.Equal(TimeSpan.FromSeconds(110), session.GetRestRemaining(T0.AddMinutes(5)));
    }

    [Fact]
    public void ASkipEndsTheRest()
    {
        (WorkoutSession session, Guid squat) = ActiveSessionWithSquat();
        Assert.Equal(SessionChange.Applied, session.StartRest(squat, T0, Ninety));

        Assert.Equal(SessionChange.Applied, session.SkipRest());

        Assert.Null(session.Rest);
        Assert.Null(session.GetRestRemaining(T0.AddSeconds(5)));
    }

    [Fact]
    public void ASkipOrAnAdjustmentWithoutARestIsRejected()
    {
        (WorkoutSession session, _) = ActiveSessionWithSquat();

        Assert.Equal(SessionChange.NoRest, session.SkipRest());
        Assert.Equal(SessionChange.NoRest, session.AdjustRest(TimeSpan.FromSeconds(15)));
    }

    [Fact]
    public void ANewRestReplacesTheRestBefore()
    {
        (WorkoutSession session, Guid squat) = ActiveSessionWithSquat();
        Guid row = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddActivity(row, Exercises.Custom("Row", MeasurementForm.WeightAndReps)));
        Assert.Equal(SessionChange.Applied, session.StartRest(squat, T0, Ninety));

        Assert.Equal(SessionChange.Applied, session.StartRest(row, T0.AddSeconds(40), TimeSpan.FromSeconds(120)));

        Assert.Equal(new RestTimer(row, T0.AddSeconds(40), TimeSpan.FromSeconds(120)), session.Rest);
    }

    [Fact]
    public void OnlyAnActiveSessionStartsARestForAStrengthActivity()
    {
        (WorkoutSession session, Guid squat) = ActiveSessionWithSquat();
        Guid bike = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddCardioActivity(bike, CardioType.IndoorCycling));

        Assert.Equal(SessionChange.FormMismatch, session.StartRest(bike, T0, Ninety));
        Assert.Equal(SessionChange.UnknownActivity, session.StartRest(Guid.NewGuid(), T0, Ninety));
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddMinutes(1)));
        Assert.Equal(SessionChange.InvalidState, session.StartRest(squat, T0.AddMinutes(2), Ninety));
        Assert.Null(session.Rest);
    }

    [Fact]
    public void ARestDurationOutsideZeroToOneDayIsRefused()
    {
        (WorkoutSession session, Guid squat) = ActiveSessionWithSquat();

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => session.StartRest(squat, T0, TimeSpan.FromSeconds(-1)));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => session.StartRest(squat, T0, TimeSpan.FromDays(1).Add(TimeSpan.FromSeconds(1))));
        _ = Assert.Throws<ArgumentOutOfRangeException>(() => session.StartRest(squat, T0, TimeSpan.FromMilliseconds(1500)));
    }

    [Fact]
    public void ARemovedActivityTakesItsRestWithIt()
    {
        (WorkoutSession session, Guid squat) = ActiveSessionWithSquat();
        Assert.Equal(SessionChange.Applied, session.StartRest(squat, T0, Ninety));

        Assert.Equal(SessionChange.Applied, session.RemoveActivity(squat));

        Assert.Null(session.Rest);
    }

    [Fact]
    public void ACompletedSessionHasNoRest()
    {
        (WorkoutSession session, Guid squat) = ActiveSessionWithSquat();
        Assert.Equal(SessionChange.Applied, session.StartRest(squat, T0, Ninety));

        Assert.Equal(SessionChange.Applied, session.Complete(T0.AddSeconds(30)));

        Assert.Null(session.Rest);
    }

    [Fact]
    public void ARestoredPausedSessionKeepsTheFrozenRemainingTime()
    {
        Guid squat = Guid.NewGuid();
        SessionActivity activity = new(squat, Exercises.Snapshot("Squat", MeasurementForm.WeightAndReps), []);

        WorkoutSession session = WorkoutSession.Restore(
            Guid.NewGuid(),
            WorkoutSessionState.Paused,
            [new ActivePeriod(T0, T0.AddSeconds(30))],
            [activity],
            new RestTimer(squat, T0, Ninety));

        Assert.Equal(TimeSpan.FromSeconds(60), session.GetRestRemaining(T0.AddHours(6)));
    }

    [Fact]
    public void ARestoredRestForAnUnknownActivityIsRejected()
    {
        _ = Assert.Throws<System.IO.InvalidDataException>(() => WorkoutSession.Restore(
            Guid.NewGuid(),
            WorkoutSessionState.Active,
            [new ActivePeriod(T0, End: null)],
            [],
            new RestTimer(Guid.NewGuid(), T0, Ninety)));
    }

    [Fact]
    public void TheOverrunIsNullWithoutARestAndZeroWhileItRuns()
    {
        (WorkoutSession session, Guid squat) = ActiveSessionWithSquat();
        Assert.Null(session.GetRestOverrun(T0));

        Assert.Equal(SessionChange.Applied, session.StartRest(squat, T0, Ninety));

        Assert.Equal(TimeSpan.Zero, session.GetRestOverrun(T0.AddSeconds(89)));
        Assert.Equal(TimeSpan.Zero, session.GetRestOverrun(T0.AddSeconds(90)));
    }

    [Fact]
    public void TheOverrunCountsActiveTimePastTheEndOfTheRestAndPauseFreezesIt()
    {
        (WorkoutSession session, Guid squat) = ActiveSessionWithSquat();
        Assert.Equal(SessionChange.Applied, session.StartRest(squat, T0, Ninety));

        Assert.Equal(TimeSpan.FromSeconds(7), session.GetRestOverrun(T0.AddSeconds(97)));
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddSeconds(100)));
        Assert.Equal(TimeSpan.FromSeconds(10), session.GetRestOverrun(T0.AddMinutes(30)));
    }

    private static (WorkoutSession Session, Guid ActivityId) ActiveSessionWithSquat()
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.Start(T0));
        Guid squat = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddActivity(squat, Exercises.Custom("Squat", MeasurementForm.WeightAndReps)));
        return (session, squat);
    }
}

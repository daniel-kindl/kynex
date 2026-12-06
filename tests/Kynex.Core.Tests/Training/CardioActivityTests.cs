using System;
using System.Linq;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class CardioActivityTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TheLastLoggedTimeIsTheLatestSetOrTheStartOfTheCardio()
    {
        SessionActivity bare = new(Guid.NewGuid(), Exercises.Snapshot("Squat", MeasurementForm.WeightAndReps), []);
        SessionActivity lifted = new(
            Guid.NewGuid(),
            Exercises.Snapshot("Squat", MeasurementForm.WeightAndReps),
            [new WorkingSet(Guid.NewGuid(), Measurements.Lift(60m, 8), T0.AddMinutes(5)), new WorkingSet(Guid.NewGuid(), Measurements.Lift(60m, 8), T0.AddMinutes(2))]);
        SessionActivity ridden = new(Guid.NewGuid(), new CardioEntry(CardioType.Walking, distance: null, resistance: null), new ActivePeriod(T0.AddMinutes(9), End: null));
        SessionActivity notStarted = new(Guid.NewGuid(), new CardioEntry(CardioType.Walking, distance: null, resistance: null));

        Assert.Null(bare.LastLoggedAt);
        Assert.Equal(T0.AddMinutes(5), lifted.LastLoggedAt);
        Assert.Equal(T0.AddMinutes(9), ridden.LastLoggedAt);
        Assert.Null(notStarted.LastLoggedAt);
    }

    [Fact]
    public void TwoActivitiesLoggedAtTheSameInstantGiveTheLaterOneInTheWorkout()
    {
        WorkoutSession session = SessionIn(WorkoutSessionState.Active);
        Guid squat = Guid.NewGuid();
        Guid bike = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddActivity(squat, Exercises.Custom("Squat", MeasurementForm.WeightAndReps)));
        Assert.Equal(SessionChange.Applied, session.AddCardioActivity(bike, CardioType.IndoorCycling));
        Assert.Null(session.MostRecentActivityId);
        Assert.Equal(SessionChange.Applied, session.RecordSet(squat, new WorkingSet(Guid.NewGuid(), Measurements.Lift(60m, 8), T0.AddMinutes(3))));
        Assert.Equal(SessionChange.Applied, session.StartCardio(bike, T0.AddMinutes(3)));

        Assert.Equal(bike, session.MostRecentActivityId);
    }

    [Theory]
    [InlineData(WorkoutSessionState.Draft)]
    [InlineData(WorkoutSessionState.Active)]
    public void ADraftOrActiveSessionAddsACardioActivityWithAllValuesAbsent(WorkoutSessionState state)
    {
        WorkoutSession session = SessionIn(state);
        Guid activityId = Guid.NewGuid();

        SessionChange change = session.AddCardioActivity(activityId, CardioType.Walking);

        Assert.Equal(SessionChange.Applied, change);
        SessionActivity activity = Assert.Single(session.Activities);
        Assert.Equal(activityId, activity.Id);
        Assert.True(activity.IsCardio);
        Assert.Null(activity.Exercise);
        Assert.Null(activity.Form);
        Assert.Equal(new CardioEntry(CardioType.Walking, distance: null, resistance: null), activity.Cardio);
        Assert.Empty(activity.Sets);
    }

    [Theory]
    [InlineData(WorkoutSessionState.Paused)]
    [InlineData(WorkoutSessionState.Completed)]
    [InlineData(WorkoutSessionState.Discarded)]
    public void OnlyADraftOrActiveSessionAddsACardioActivity(WorkoutSessionState state)
    {
        WorkoutSession session = SessionIn(state);

        Assert.Equal(SessionChange.InvalidState, session.AddCardioActivity(Guid.NewGuid(), CardioType.Running));
        Assert.Empty(session.Activities);
    }

    [Fact]
    public void ACardioActivityWithAnIdentifierThatIsInUseIsRejected()
    {
        WorkoutSession session = SessionIn(WorkoutSessionState.Active);
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddActivity(activityId, Exercises.Custom("Row", MeasurementForm.WeightAndReps)));

        Assert.Equal(SessionChange.DuplicateIdentifier, session.AddCardioActivity(activityId, CardioType.Running));
        Assert.False(Assert.Single(session.Activities).IsCardio);
    }

    [Fact]
    public void AnUndefinedCardioTypeIsRefused()
    {
        WorkoutSession session = SessionIn(WorkoutSessionState.Active);

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => session.AddCardioActivity(Guid.NewGuid(), (CardioType)42));
        Assert.Empty(session.Activities);
    }

    [Fact]
    public void ACardioActivityKeepsItsPlaceBetweenStrengthActivities()
    {
        WorkoutSession session = SessionIn(WorkoutSessionState.Active);
        Guid squat = Guid.NewGuid();
        Guid bike = Guid.NewGuid();
        Guid row = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddActivity(squat, Exercises.Custom("Squat", MeasurementForm.WeightAndReps)));
        Assert.Equal(SessionChange.Applied, session.AddCardioActivity(bike, CardioType.IndoorCycling));
        Assert.Equal(SessionChange.Applied, session.AddActivity(row, Exercises.Custom("Row", MeasurementForm.WeightAndReps)));

        Assert.Equal(SessionChange.Applied, session.MoveActivity(bike, 0));

        Assert.Equal([bike, squat, row], session.Activities.Select(static activity => activity.Id));
        Assert.Equal(SessionChange.Applied, session.RemoveActivity(bike));
        Assert.Equal([squat, row], session.Activities.Select(static activity => activity.Id));
    }

    [Fact]
    public void AnActiveSessionRecordsTheCardioValues()
    {
        (WorkoutSession session, Guid activityId) = ActiveSessionWithCardio(CardioType.IndoorCycling);
        Distance distance = Metres(15_000);
        Resistance resistance = Level(7);

        SessionChange change = session.RecordCardio(activityId, distance, resistance);

        Assert.Equal(SessionChange.Applied, change);
        Assert.Equal(new CardioEntry(CardioType.IndoorCycling, distance, resistance), Assert.Single(session.Activities).Cardio);
    }

    [Fact]
    public void AnActiveSessionRecordsAnOptionalHeartRateWithNoSensor()
    {
        (WorkoutSession session, Guid activityId) = ActiveSessionWithCardio(CardioType.Running);
        Assert.True(HeartRateBpm.TryFromBeatsPerMinute(150, out HeartRateBpm? average));
        Assert.True(HeartRateBpm.TryFromBeatsPerMinute(176, out HeartRateBpm? peak));

        Assert.Equal(SessionChange.Applied, session.RecordCardio(activityId, distance: null, resistance: null, average, peak));
        Assert.Equal(new CardioEntry(CardioType.Running, distance: null, resistance: null, average, peak), Assert.Single(session.Activities).Cardio);

        Assert.Equal(SessionChange.Applied, session.RecordCardio(activityId, distance: null, resistance: null));
        Assert.Null(Assert.Single(session.Activities).Cardio!.AverageHeartRate);
        Assert.Null(Assert.Single(session.Activities).Cardio!.PeakHeartRate);
    }

    [Fact]
    public void RecordingAnAbsentValueMakesItAbsentAgain()
    {
        (WorkoutSession session, Guid activityId) = ActiveSessionWithCardio(CardioType.Running);
        Assert.Equal(SessionChange.Applied, session.RecordCardio(activityId, Metres(5_000), resistance: null));

        Assert.Equal(SessionChange.Applied, session.RecordCardio(activityId, distance: null, resistance: null));

        CardioEntry entry = Assert.Single(session.Activities).Cardio!;
        Assert.Null(entry.Distance);
        Assert.Null(entry.Resistance);
        Assert.Equal(CardioType.Running, entry.Type);
    }

    [Theory]
    [InlineData(WorkoutSessionState.Draft)]
    [InlineData(WorkoutSessionState.Paused)]
    [InlineData(WorkoutSessionState.Completed)]
    public void OnlyAnActiveSessionRecordsCardioValues(WorkoutSessionState state)
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddCardioActivity(activityId, CardioType.Walking));
        MoveTo(session, state);

        Assert.Equal(SessionChange.InvalidState, session.RecordCardio(activityId, Metres(1_000), resistance: null));
        Assert.Null(Assert.Single(session.Activities).Cardio!.Distance);
    }

    [Fact]
    public void CardioValuesForAnUnknownActivityAreRejected()
    {
        (WorkoutSession session, _) = ActiveSessionWithCardio(CardioType.Walking);

        Assert.Equal(SessionChange.UnknownActivity, session.RecordCardio(Guid.NewGuid(), Metres(1_000), resistance: null));
    }

    [Fact]
    public void AStrengthActivityRefusesCardioValuesAndACardioActivityRefusesASet()
    {
        WorkoutSession session = SessionIn(WorkoutSessionState.Active);
        Guid squat = Guid.NewGuid();
        Guid bike = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddActivity(squat, Exercises.Custom("Squat", MeasurementForm.WeightAndReps)));
        Assert.Equal(SessionChange.Applied, session.AddCardioActivity(bike, CardioType.IndoorCycling));

        Assert.Equal(SessionChange.FormMismatch, session.RecordCardio(squat, Metres(1_000), resistance: null));
        Assert.Equal(SessionChange.FormMismatch, session.RecordSet(bike, new WorkingSet(Guid.NewGuid(), Measurements.Lift(60m, 8), T0.AddMinutes(1))));
        Assert.All(session.Activities, static activity => Assert.Empty(activity.Sets));
        Assert.Null(session.Activities[0].Cardio);
    }

    [Fact]
    public void ACardioActivityCompletesWithNoValuesAndNoSensor()
    {
        (WorkoutSession session, _) = ActiveSessionWithCardio(CardioType.GenericCardio);

        Assert.Equal(SessionChange.Applied, session.Complete(T0.AddMinutes(30)));

        Assert.Equal(WorkoutSessionState.Completed, session.State);
        Assert.Equal(new CardioEntry(CardioType.GenericCardio, distance: null, resistance: null), Assert.Single(session.Activities).Cardio);
    }

    [Fact]
    public void ARestoredSessionKeepsItsCardioActivity()
    {
        CardioEntry entry = new(CardioType.Running, Metres(8_000), resistance: null);
        SessionActivity cardio = new(Guid.NewGuid(), entry);

        WorkoutSession session = WorkoutSession.Restore(Guid.NewGuid(), WorkoutSessionState.Completed, [new ActivePeriod(T0, T0.AddMinutes(40))], [cardio]);

        SessionActivity restored = Assert.Single(session.Activities);
        Assert.Equal(cardio.Id, restored.Id);
        Assert.Equal(entry, restored.Cardio);
        Assert.Null(restored.Exercise);
    }

    private static (WorkoutSession Session, Guid ActivityId) ActiveSessionWithCardio(CardioType type)
    {
        WorkoutSession session = SessionIn(WorkoutSessionState.Active);
        Guid activityId = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddCardioActivity(activityId, type));
        return (session, activityId);
    }

    private static Distance Metres(int metres)
    {
        Assert.True(Distance.TryFromMetres(metres, out Distance? distance));
        return distance;
    }

    private static Resistance Level(int level)
    {
        Assert.True(Resistance.TryFromLevel(level, out Resistance? resistance));
        return resistance;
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
    }
}

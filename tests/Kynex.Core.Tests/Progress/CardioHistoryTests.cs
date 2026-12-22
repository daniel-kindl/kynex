using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Progress;

/// <summary>R11: the values of the cardio page. Each expected value is a literal that the test states.</summary>
public sealed class CardioHistoryTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);
    private static readonly HeartRateSensor s_strap = new("A0:B1:C2:D3:E4:F5", "Strap");

    [Fact]
    public void APauseCountsNeitherAsTimeNorInThePace()
    {
        WorkoutSession session = Started();
        Guid run = Add(session, CardioType.Running, 5000);
        Assert.Equal(SessionChange.Applied, session.StartCardio(run, T0));
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddMinutes(10)));
        Assert.Equal(SessionChange.Applied, session.Resume(T0.AddMinutes(13)));
        Assert.Equal(SessionChange.Applied, session.StopCardio(run, T0.AddMinutes(40)));
        Assert.Equal(SessionChange.Applied, session.Complete(T0.AddMinutes(45)));

        CardioWorkout workout = CardioHistory.Of(session, [], CardioType.Running);

        Assert.Equal(TimeSpan.FromMinutes(37), workout.Time);
        Assert.Equal(5000, workout.Metres);
        // 37 min = 2,220 s over 5 km.
        Assert.Equal(444m, workout.SecondsPerKilometre);
        Assert.Null(workout.AverageHeartRate);
        Assert.Equal((session.Id, T0), (workout.SessionId, workout.StartedAt));
    }

    [Fact]
    public void TheBlocksOfOneTypeInAWorkoutCountTogetherAndOnlyABlockWithADistanceCountsInThePace()
    {
        WorkoutSession session = Started();
        Run(session, Add(session, CardioType.Running, 2000), 0, 10);
        Run(session, Add(session, CardioType.Walking, 900), 10, 20);
        Run(session, Add(session, CardioType.Running, metres: null), 20, 40);
        Run(session, Add(session, CardioType.Running, 1000), 40, 44);
        Assert.Equal(SessionChange.Applied, session.Complete(T0.AddMinutes(50)));

        CardioWorkout workout = CardioHistory.Of(session, [], CardioType.Running);

        Assert.Equal(TimeSpan.FromMinutes(34), workout.Time);
        Assert.Equal(3000, workout.Metres);
        // 14 min = 840 s over 3 km.
        Assert.Equal(280m, workout.SecondsPerKilometre);
    }

    [Fact]
    public void TheHeartRateIsTheTimeWeightedAverageInsideTheBlock()
    {
        WorkoutSession session = Started();
        Guid run = Add(session, CardioType.Running, metres: null);
        Assert.Equal(SessionChange.Applied, session.StartCardio(run, T0.AddSeconds(10)));
        Assert.Equal(SessionChange.Applied, session.StopCardio(run, T0.AddSeconds(20)));
        Assert.Equal(SessionChange.Applied, session.Complete(T0.AddSeconds(60)));
        HeartRateEntry[] ledger = [Sample(0, 60), Sample(8, 120), Sample(13, 150), Sample(19, 159), Sample(30, 200)];

        // 120 bpm from 10 to 13 s, 150 bpm from 13 to 18 s and 159 bpm from 19 to 20 s: 1,269 / 9.
        Assert.Equal(141m, CardioHistory.Of(session, ledger, CardioType.Running).AverageHeartRate);
    }

    [Fact]
    public void TheHeartRateWeightsTwoBlocksByTheirCoveredTimeWithoutThePause()
    {
        WorkoutSession session = Started();
        Guid first = Add(session, CardioType.Running, metres: null);
        Assert.Equal(SessionChange.Applied, session.StartCardio(first, T0));
        Assert.Equal(SessionChange.Applied, session.Pause(T0.AddSeconds(4)));
        Assert.Equal(SessionChange.Applied, session.Resume(T0.AddSeconds(14)));
        Assert.Equal(SessionChange.Applied, session.StopCardio(first, T0.AddSeconds(20)));
        Guid second = Add(session, CardioType.Running, metres: null);
        Assert.Equal(SessionChange.Applied, session.StartCardio(second, T0.AddSeconds(30)));
        Assert.Equal(SessionChange.Applied, session.StopCardio(second, T0.AddSeconds(33)));
        Assert.Equal(SessionChange.Applied, session.Complete(T0.AddSeconds(60)));
        HeartRateEntry[] ledger = [Sample(0, 120), Sample(6, 200), Sample(14, 150), Sample(30, 170)];

        // 120 bpm for 4 s up to the pause, 150 bpm for 5 s and 170 bpm for 3 s: 1,740 / 12. The 200 bpm is in the pause.
        Assert.Equal(145m, CardioHistory.Of(session, ledger, CardioType.Running).AverageHeartRate);
    }

    [Fact]
    public void ReadingsOutsideTheBlockAndATypedAverageGiveNoHeartRate()
    {
        WorkoutSession session = Started();
        Guid run = Add(session, CardioType.Running, metres: null);
        Assert.True(HeartRateBpm.TryFromBeatsPerMinute(150, out HeartRateBpm? typed));
        Assert.Equal(SessionChange.Applied, session.RecordCardio(run, distance: null, resistance: null, typed, peakHeartRate: null));
        Run(session, run, 1, 2);
        Assert.Equal(SessionChange.Applied, session.Complete(T0.AddMinutes(5)));

        Assert.Null(CardioHistory.Of(session, [Sample(0, 100), Sample(180, 120)], CardioType.Running).AverageHeartRate);
    }

    [Fact]
    public void ABlockThatDidNotStartHasOnlyItsDistance()
    {
        WorkoutSession session = Started();
        _ = Add(session, CardioType.Walking, 2500);
        Assert.Equal(SessionChange.Applied, session.Complete(T0.AddMinutes(5)));

        CardioWorkout workout = CardioHistory.Of(session, [], CardioType.Walking);

        Assert.Equal(2500, workout.Metres);
        Assert.Null(workout.Time);
        Assert.Null(workout.SecondsPerKilometre);
    }

    [Fact]
    public void RunningAndWalkingHaveAPaceAndTheOthersATime()
    {
        CardioMetric[] onFoot = [CardioMetric.Pace, CardioMetric.Distance, CardioMetric.HeartRate];
        CardioMetric[] other = [CardioMetric.Time, CardioMetric.Distance, CardioMetric.HeartRate];

        Assert.Equal(onFoot, CardioHistory.MetricsOf(CardioType.Running));
        Assert.Equal(onFoot, CardioHistory.MetricsOf(CardioType.Walking));
        Assert.Equal(other, CardioHistory.MetricsOf(CardioType.IndoorCycling));
        Assert.Equal(other, CardioHistory.MetricsOf(CardioType.GenericCardio));
    }

    [Fact]
    public void AWorkoutWithoutTheValueHasNoPoint()
    {
        CardioWorkout[] workouts = [Workout(0, 5000, 30, 300m, 150m), Workout(1, metres: null, 20, pace: null, 140m), Workout(2, 4000, 25, 375m, heartRate: null)];

        Assert.Equal([300m, 375m], Values(workouts, CardioMetric.Pace));
        Assert.Equal([5000m, 4000m], Values(workouts, CardioMetric.Distance));
        Assert.Equal([1800m, 1200m, 1500m], Values(workouts, CardioMetric.Time));
        Assert.Equal([150m, 140m], Values(workouts, CardioMetric.HeartRate));
    }

    [Fact]
    public void TheBestPaceIsTheLowestAndTheEarliestPointWinsATie()
    {
        CardioWorkout[] workouts = [Workout(0, 5000, 30, 360m, 150m), Workout(1, 6000, 30, 300m, 130m), Workout(2, 6000, 30, 300m, 160m)];

        Assert.Equal(T0.AddDays(1), CardioHistory.Best(CardioHistory.Points(workouts, CardioMetric.Pace), CardioMetric.Pace)!.StartedAt);
        Assert.Equal(T0.AddDays(1), CardioHistory.Best(CardioHistory.Points(workouts, CardioMetric.Distance), CardioMetric.Distance)!.StartedAt);
        Assert.Equal(T0, CardioHistory.Best(CardioHistory.Points(workouts, CardioMetric.Time), CardioMetric.Time)!.StartedAt);
        Assert.Null(CardioHistory.Best([], CardioMetric.Pace));
    }

    [Fact]
    public void AHeartRateHasNoBest()
    {
        Assert.Null(CardioHistory.Best(CardioHistory.Points([Workout(0, 5000, 30, 360m, 150m)], CardioMetric.HeartRate), CardioMetric.HeartRate));
    }

    private static IEnumerable<decimal> Values(CardioWorkout[] workouts, CardioMetric metric)
    {
        return CardioHistory.Points(workouts, metric).Select(static point => point.Value);
    }

    private static CardioWorkout Workout(int day, int? metres, int minutes, decimal? pace, decimal? heartRate)
    {
        return new CardioWorkout(Guid.NewGuid(), T0.AddDays(day), UtcOffset: null, metres, TimeSpan.FromMinutes(minutes), pace, heartRate);
    }

    private static WorkoutSession Started()
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.Start(T0));
        return session;
    }

    private static Guid Add(WorkoutSession session, CardioType type, int? metres)
    {
        Guid id = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddCardioActivity(id, type));
        if (metres is { } value)
        {
            Assert.True(Distance.TryFromMetres(value, out Distance? distance));
            Assert.Equal(SessionChange.Applied, session.RecordCardio(id, distance, resistance: null, averageHeartRate: null, peakHeartRate: null));
        }

        return id;
    }

    private static void Run(WorkoutSession session, Guid id, int fromMinute, int toMinute)
    {
        Assert.Equal(SessionChange.Applied, session.StartCardio(id, T0.AddMinutes(fromMinute)));
        Assert.Equal(SessionChange.Applied, session.StopCardio(id, T0.AddMinutes(toMinute)));
    }

    private static HeartRateEntry Sample(int second, int beatsPerMinute)
    {
        return HeartRateEntry.Sample(s_strap, beatsPerMinute, SensorContact.Detected, new HeartRateReceipt(T0.AddSeconds(second), TimeSpan.FromSeconds(1000 + second)));
    }
}

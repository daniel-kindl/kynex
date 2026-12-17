using System;
using System.Globalization;
using Kynex.Core.HeartRate;
using Kynex.Core.Training;
using Kynex.Infrastructure.Tests.Backup;
using Xunit;

namespace Kynex.Infrastructure.Tests.Storage;

internal static class AnalysisHistory
{
    private static readonly DateTimeOffset Start = new(2023, 1, 1, 23, 30, 0, TimeSpan.Zero);

    internal static void Save(IWorkoutSessionUnit unit, Day day, bool discarded = false)
    {
        Guid id = new(day.Week, 0, 1, 0, 0, 0, 0, 0, 0, 0, 1);
        Guid Child(byte number)
        {
            return new(day.Week, 0, 1, 0, 0, 0, 0, 0, 0, 0, number);
        }
        DateTimeOffset start = day.Time;
        ExerciseDefinition bench = BackupHistory.Bench;
        ExerciseSnapshot exercise = new(bench.Id, bench.BuiltInKey, bench.Name, bench.Form);
        Distance? distance = null;
        if (day.HasDistance)
        {
            Assert.True(Distance.TryFromMetres(day.Metres, out distance));
        }

        SessionActivity lift = new(Child(2), exercise, [
            new WorkingSet(Child(3), Measurements.Lift(40, 10), start.AddMinutes(1)) { IsWarmup = true },
            new WorkingSet(Child(4), Measurements.Lift(day.Weight, day.Week == 1 ? 2 : day.Reps), start.AddMinutes(3)) { InitialRest = TimeSpan.FromSeconds(90) },
            new WorkingSet(Child(5), Measurements.Lift(day.Weight, 4), start.AddMinutes(6)),
        ]);
        SessionActivity run = new(Child(6), new CardioEntry(CardioType.Running, distance, resistance: null), new ActivePeriod(start.AddMinutes(8), start.AddMinutes(30)));
        WorkoutSession session = WorkoutSession.Restore(id, discarded ? WorkoutSessionState.Discarded : WorkoutSessionState.Completed,
            [new ActivePeriod(start, start.AddMinutes(15)), new ActivePeriod(start.AddMinutes(17), start.AddMinutes(32))],
            [lift, run], rest: null, new SessionMetadata(1, Notes: null, TimeSpan.FromHours(1)));
        unit.Save(session);
        if (day.Week == 1)
        {
            Assert.Equal(SessionChange.Applied, session.Correct(workout => workout.CorrectSet(Child(4), Measurements.Lift(day.Weight, day.Reps))));
            unit.Save(session);
        }

        HeartRateReceipt At(int seconds)
        {
            return new(start.AddSeconds(seconds), TimeSpan.FromSeconds(seconds));
        }
        HeartRateSensor sensor = BackupHistory.Chest;
        unit.AppendHeartRate(id, HeartRateEntry.Sample(sensor, day.Pulse - 10, SensorContact.Detected, At(500)));
        unit.AppendHeartRate(id, HeartRateEntry.Sample(sensor, 90, SensorContact.Detected, At(930)));
        unit.AppendHeartRate(id, HeartRateEntry.Sample(sensor, day.Pulse, SensorContact.Detected, At(1799)));
        if (day.Gap)
        {
            unit.AppendHeartRate(id, HeartRateEntry.Event(HeartRateEntryKind.Stale, sensor, At(1810)));
            unit.AppendHeartRate(id, HeartRateEntry.Event(HeartRateEntryKind.Disconnected, sensor, At(1815)));
            unit.AppendHeartRate(id, HeartRateEntry.Event(HeartRateEntryKind.Interrupted, sensor, At(1820)));
        }
        else
        {
            unit.AppendHeartRate(id, HeartRateEntry.Sample(sensor, day.Pulse - 20, SensorContact.Detected, At(1860)));
        }
    }

    internal sealed record Day(int Week)
    {
        public DateTimeOffset Time => Start.AddDays(Week * 7);
        public string Date => Time.AddHours(1).ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        public int Weight => 80 + (Week % 2 * 10);
        public int Reps => 5 + (Week % 3);
        public bool HasDistance => Week % 5 != 0;
        public int Metres => Week % 2 == 0 ? 3000 : 4000;
        public int Pulse => 150 + (Week % 10);
        public bool Gap => Week % 4 == 0;
    }
}

using System;
using System.Collections.Generic;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

/// <summary>The completed workouts of the BK-001 fixture: strength with warm-ups, targets and rest, and cardio with a ledger.</summary>
internal static class FixtureWorkouts
{
    public static WorkoutSession Strength(Guid id, long revision)
    {
        DateTimeOffset start = BackupHistory.Start.AddDays(id == BackupHistory.DeletedId ? 2 : 0);
        ExerciseDefinition benchPress = BackupHistory.Bench;
        ExerciseSnapshot bench = new(benchPress.Id, benchPress.BuiltInKey, benchPress.Name, benchPress.Form);
        ExerciseSnapshot landmine = new(BackupHistory.LandmineId, builtInKey: null, "Landmine press", MeasurementForm.WeightAndReps);
        ExerciseSnapshot plank = new(exerciseId: null, builtInKey: null, "Plank", MeasurementForm.Duration);
        List<SessionActivity> activities =
        [
            new(Child(id, 0xa1), bench, [
                new WorkingSet(Child(id, 0xb1), Measurements.Lift(40m, 10), start.AddMinutes(5)) { IsWarmup = true },
                new WorkingSet(Child(id, 0xb2), Measurements.Lift(82.5m, 5), start.AddMinutes(9)) { InitialRest = TimeSpan.FromSeconds(150) },
                new WorkingSet(Child(id, 0xb3), Measurements.Lift(82.5m, 5), start.AddMinutes(13)),
            ], [Measurements.Lift(80m, 5), Measurements.Lift(80m, 5)], TimeSpan.FromSeconds(180)),
            new(Child(id, 0xa2), landmine, [new WorkingSet(Child(id, 0xb4), Measurements.Lift(25m, 12), start.AddMinutes(20))]),
            new(Child(id, 0xa3), plank, [new WorkingSet(Child(id, 0xb5), Measurements.Of(MeasurementForm.Duration, kilograms: null, repetitions: null, seconds: 60), start.AddMinutes(30))]),
        ];
        return WorkoutSession.Restore(
            id,
            WorkoutSessionState.Completed,
            [new ActivePeriod(start, start.AddMinutes(20)), new ActivePeriod(start.AddMinutes(25), start.AddMinutes(50))],
            activities,
            rest: null,
            new SessionMetadata(revision, "Felt strong", TimeSpan.FromMinutes(60)));
    }

    public static WorkoutSession WithNotes(Guid id, long revision, string notes)
    {
        WorkoutSession fixture = Strength(id, revision);
        return WorkoutSession.Restore(
            id,
            WorkoutSessionState.Completed,
            fixture.ActivePeriods,
            fixture.Activities,
            rest: null,
            new SessionMetadata(revision, notes, fixture.UtcOffset));
    }

    public static WorkoutSession Cardio()
    {
        DateTimeOffset start = BackupHistory.Start.AddDays(1);
        Assert.True(Distance.TryFromMetres(12_400, out Distance? distance));
        Assert.True(Resistance.TryFromLevel(6, out Resistance? resistance));
        Assert.True(HeartRateBpm.TryFromBeatsPerMinute(142, out HeartRateBpm? average));
        Assert.True(HeartRateBpm.TryFromBeatsPerMinute(171, out HeartRateBpm? peak));
        CardioEntry cardio = new(CardioType.IndoorCycling, distance, resistance, average, peak);
        return WorkoutSession.Restore(
            BackupHistory.CardioId,
            WorkoutSessionState.Completed,
            [new ActivePeriod(start, start.AddMinutes(40))],
            [new SessionActivity(Child(BackupHistory.CardioId, 0xa1), cardio, new ActivePeriod(start.AddMinutes(1), start.AddMinutes(39)))],
            rest: null,
            new SessionMetadata(1, Notes: null, TimeSpan.FromMinutes(-300)));
    }

    public static SessionZoneView ZoneView()
    {
        Assert.True(ZoneSnapshot.TryRestore(MaximumSource.AgeEstimate, 185, [93, 111, 130, 148, 167, 185], out ZoneSnapshot? snapshot));
        return new SessionZoneView(1, snapshot, BackupHistory.Start.AddDays(1).AddHours(1));
    }

    public static IReadOnlyList<HeartRateEntry> Ledger()
    {
        DateTimeOffset start = BackupHistory.Start.AddDays(1);
        HeartRateSensor chest = BackupHistory.Chest;
        HeartRateSensor arm = BackupHistory.Arm;
        return
        [
            HeartRateEntry.Event(HeartRateEntryKind.Connected, chest, new HeartRateReceipt(start, TimeSpan.FromSeconds(10))),
            HeartRateEntry.Sample(chest, 121, SensorContact.Detected, new HeartRateReceipt(start.AddSeconds(1), TimeSpan.FromSeconds(11))),
            HeartRateEntry.Sample(chest, 135, SensorContact.NotSupported, new HeartRateReceipt(start.AddSeconds(2), TimeSpan.FromSeconds(12))),
            HeartRateEntry.Event(HeartRateEntryKind.Disconnected, chest, new HeartRateReceipt(start.AddSeconds(3), TimeSpan.FromSeconds(13))),
            HeartRateEntry.Event(HeartRateEntryKind.BluetoothOff, sensor: null, new HeartRateReceipt(start.AddSeconds(4), TimeSpan.FromSeconds(14))),
            HeartRateEntry.Event(HeartRateEntryKind.SourceChanged, arm, new HeartRateReceipt(start.AddSeconds(5), TimeSpan.FromSeconds(15))),
            HeartRateEntry.Sample(arm, 150, SensorContact.NotDetected, new HeartRateReceipt(start.AddSeconds(6), TimeSpan.FromSeconds(16))),
            HeartRateEntry.Event(HeartRateEntryKind.Stopped, arm, new HeartRateReceipt(start.AddSeconds(7), TimeSpan.FromSeconds(17))),
        ];
    }

    public static Guid Child(Guid id, byte number)
    {
        byte[] bytes = id.ToByteArray();
        bytes[0] = number;
        return new Guid(bytes);
    }
}

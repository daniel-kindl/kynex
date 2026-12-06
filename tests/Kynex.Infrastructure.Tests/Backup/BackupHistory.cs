using System;
using System.Threading;
using System.Threading.Tasks;
using Kynex.Core.HeartRate;
using Kynex.Core.Progress;
using Kynex.Core.Schedule;
using Kynex.Core.Training;
using Kynex.Infrastructure.Storage;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

/// <summary>
/// The BK-001 fixture: a complete synthetic local history with each kind of record that a backup must keep. Each value is
/// fixed, so two calls give the same history with the same identifiers.
/// </summary>
internal static class BackupHistory
{
    public static readonly DateTimeOffset Start = new(2026, 3, 2, 6, 0, 0, TimeSpan.Zero);

    public static readonly Guid StrengthId = Fixed(0x0b9a2c1e, 0x01);
    public static readonly Guid CardioId = Fixed(0x0b9a2c1e, 0x02);
    public static readonly Guid DeletedId = Fixed(0x0b9a2c1e, 0x03);
    public static readonly Guid LandmineId = Fixed(0x0b9a2c1e, 0x10);
    public static readonly Guid OldCurlId = Fixed(0x0b9a2c1e, 0x11);
    public static readonly Guid PushDayId = Fixed(0x0b9a2c1e, 0x20);
    public static readonly Guid AssignmentId = Fixed(0x0b9a2c1e, 0x30);

    public static readonly HeartRateSensor Chest = new("A0:B1:C2:D3:E4:F5", "Chest strap");
    public static readonly HeartRateSensor Arm = new("10:20:30:40:50:60", "Arm band");

    private static CancellationToken Cancel => TestContext.Current.CancellationToken;

    public static ExerciseDefinition Bench => BuiltInExercises.All[3];

    public static ExerciseDefinition Landmine => new(LandmineId, "Landmine press", MeasurementForm.WeightAndReps, BuiltInKey: null, IsArchived: false);

    public static ExerciseDefinition OldCurl => new(OldCurlId, "Old curl", MeasurementForm.Reps, BuiltInKey: null, IsArchived: true);

    public static Guid Fixed(int first, byte last)
    {
        return new Guid(first, 0x0000, 0x4000, 0x80, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, last);
    }

    /// <summary>Writes the complete fixture history into a store.</summary>
    /// <param name="store">The store.</param>
    /// <returns>The task.</returns>
    public static Task FillAsync(SqliteWorkoutStore store)
    {
        return store.UpdateAsync("fill backup fixture", static unit =>
        {
            unit.SaveCustomExercise(Landmine);
            unit.SaveCustomExercise(OldCurl);
            unit.SetFavorite(Bench.Id, isFavorite: true);
            unit.SetFavorite(LandmineId, isFavorite: true);
            unit.SaveExerciseRest(LandmineId, TimeSpan.FromSeconds(150));
            unit.SaveGlobalRest(TimeSpan.FromSeconds(100));
            unit.SaveDisplayUnits(new DisplayUnits(WeightUnit.Pounds, DistanceUnit.Miles));
            Assert.True(ZoneSettings.TryCreate(35, maximumBpm: null, ZoneSettings.DefaultPercents, out ZoneSettings? zones));
            unit.SaveZoneSettings(zones);
            unit.SaveRoutine(PushDay());
            unit.SaveSchedule(WeeklySchedule.Restore(
                remindersEnabled: true,
                [new ScheduleAssignment(AssignmentId, PushDayId, DayOfWeek.Monday, new TimeOnly(7, 30))],
                [new SkippedOccurrence(AssignmentId, new DateOnly(2026, 3, 9))]));
            unit.Save(FixtureWorkouts.Strength(StrengthId, revision: 3));
            unit.Save(FixtureWorkouts.Cardio());
            foreach (HeartRateEntry entry in FixtureWorkouts.Ledger())
            {
                unit.AppendHeartRate(CardioId, entry);
            }

            unit.AddZoneView(CardioId, FixtureWorkouts.ZoneView());
            unit.Save(FixtureWorkouts.Strength(DeletedId, revision: 1));
            unit.Delete(new WorkoutTombstone(DeletedId, 2, Start.AddDays(3)));
            return true;
        }, Cancel);
    }

    public static Routine PushDay()
    {
        ExerciseSnapshot bench = new(Bench.Id, Bench.BuiltInKey, Bench.Name, Bench.Form);
        return Routine.Restore(PushDayId, "Push day", [
            new RoutineActivity(Fixed(0x0b9a2c1e, 0x21), bench, [Measurements.Lift(80m, 5), Measurements.Lift(80m, 5)], TimeSpan.FromSeconds(180)),
            new RoutineActivity(Fixed(0x0b9a2c1e, 0x22), CardioType.IndoorCycling),
        ]);
    }
}

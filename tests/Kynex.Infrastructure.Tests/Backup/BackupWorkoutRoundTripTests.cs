using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Kynex.Core.Backup;
using Kynex.Core.Progress;
using Kynex.Core.Training;
using Kynex.Infrastructure.Backup;
using Xunit;

namespace Kynex.Infrastructure.Tests.Backup;

public sealed class BackupWorkoutRoundTripTests
{
    [Fact]
    public async Task AStrengthWorkoutKeepsEachValue()
    {
        List<BackupWorkout> workouts = await ReadWorkoutsAsync();

        WorkoutSession strength = workouts[0].Session;
        Assert.Equal(BackupHistory.StrengthId, strength.Id);
        Assert.Equal(3, strength.Revision);
        Assert.Equal("Felt strong", strength.Notes);
        Assert.Equal(TimeSpan.FromMinutes(60), strength.UtcOffset);
        Assert.Equal(FixtureWorkouts.Strength(BackupHistory.StrengthId, 3).ActivePeriods, strength.ActivePeriods);
        SessionActivity bench = strength.Activities[0];
        Assert.Equal(BackupHistory.Bench.BuiltInKey, bench.Exercise!.BuiltInKey);
        Assert.Equal(BackupHistory.Bench.Id, bench.Exercise.ExerciseId);
        Assert.Equal([true, false, false], bench.Sets.Select(static set => set.IsWarmup));
        Assert.Null(bench.Sets[0].InitialRest);
        Assert.Equal(TimeSpan.FromSeconds(150), bench.Sets[1].InitialRest);
        Assert.Equal(82.5m, bench.Sets[1].Measurement.Weight!.Kilograms);
        Assert.Equal(BackupHistory.Start.AddMinutes(9), bench.Sets[1].CompletedAt);
        Assert.Equal(2, bench.Targets.Count);
        Assert.Equal(TimeSpan.FromSeconds(180), bench.RoutineRest);
        Assert.Equal(BackupHistory.LandmineId, strength.Activities[1].Exercise!.ExerciseId);
        Assert.Equal(60, strength.Activities[2].Sets[0].Measurement.Duration!.Seconds);
        Assert.Empty(workouts[0].HeartRate);
        Assert.Empty(workouts[0].Zones);
    }

    [Fact]
    public async Task ACardioWorkoutKeepsItsValuesItsLedgerAndItsZoneView()
    {
        BackupWorkout workout = (await ReadWorkoutsAsync())[1];

        WorkoutSession cardio = workout.Session;
        Assert.Equal(TimeSpan.FromMinutes(-300), cardio.UtcOffset);
        Assert.Null(cardio.Notes);
        CardioEntry entry = cardio.Activities[0].Cardio!;
        Assert.Equal(FixtureWorkouts.Cardio().Activities[0].Cardio, entry);
        Assert.Equal(BackupHistory.Start.AddDays(1).AddMinutes(1), cardio.Activities[0].CardioPeriod!.Value.Start);
        Assert.Equal(FixtureWorkouts.Ledger(), workout.HeartRate);
        SessionZoneView view = Assert.Single(workout.Zones);
        Assert.Equal(FixtureWorkouts.ZoneView().Zones.Boundaries, view.Zones.Boundaries);
        Assert.Equal(MaximumSource.AgeEstimate, view.Zones.Source);
        Assert.Equal(1, view.Revision);
    }

    private static async Task<List<BackupWorkout>> ReadWorkoutsAsync()
    {
        using BackupReader reader = BackupReader.Open(new MemoryStream(await BackupFiles.ExportFixtureAsync().ConfigureAwait(false)), BackupLimits.Default);
        return [.. reader.ReadWorkouts()];
    }
}

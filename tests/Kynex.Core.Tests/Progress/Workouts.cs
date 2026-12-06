using System;
using System.Linq;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Progress;

/// <summary>Builds workouts with sets at known times for the progress tests.</summary>
internal static class Workouts
{
    public static readonly DateTimeOffset T0 = new(2026, 11, 2, 18, 0, 0, TimeSpan.FromHours(1));

    public static ExerciseSnapshot BuiltIn(string key)
    {
        return ExerciseSnapshot.Of(BuiltInExercises.All.Single(exercise => string.Equals(exercise.BuiltInKey, key, StringComparison.Ordinal)));
    }

    public static WorkingSet Set(SetMeasurement measurement, DateTimeOffset at, bool warmup = false)
    {
        return new WorkingSet(Guid.NewGuid(), measurement, at) { IsWarmup = warmup };
    }

    /// <summary>A completed workout that starts at <paramref name="start"/> and ends one hour later.</summary>
    /// <param name="start">The start.</param>
    /// <param name="activities">Each exercise with its sets.</param>
    public static WorkoutSession Completed(DateTimeOffset start, params (ExerciseSnapshot Exercise, WorkingSet[] Sets)[] activities)
    {
        WorkoutSession session = Open(start, activities);
        Assert.Equal(SessionChange.Applied, session.Complete(start.AddHours(1)));
        return session;
    }

    /// <summary>An active workout that starts at <paramref name="start"/>.</summary>
    /// <param name="start">The start.</param>
    /// <param name="activities">Each exercise with its sets.</param>
    public static WorkoutSession Open(DateTimeOffset start, params (ExerciseSnapshot Exercise, WorkingSet[] Sets)[] activities)
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.CreateVersion7(start));
        Assert.Equal(SessionChange.Applied, session.Start(start));
        foreach ((ExerciseSnapshot exercise, WorkingSet[] sets) in activities)
        {
            Guid activityId = Guid.NewGuid();
            Assert.Equal(SessionChange.Applied, session.AddActivity(activityId, exercise, []));
            foreach (WorkingSet set in sets)
            {
                Assert.Equal(SessionChange.Applied, session.RecordSet(activityId, set));
            }
        }

        return session;
    }
}

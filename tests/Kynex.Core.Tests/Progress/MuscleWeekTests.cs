using System;
using System.Collections.Generic;
using System.Linq;
using Kynex.Core.Progress;
using Xunit;

namespace Kynex.Core.Tests.Progress;

/// <summary>R11: the working sets of each muscle group in a week. Each expected value is a literal that the test states.</summary>
public sealed class MuscleWeekTests
{
    private static readonly DateOnly s_monday = new(2026, 12, 7);
    private static readonly DateTimeOffset s_wednesday = new(2026, 12, 9, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void ASetCountsOnceForEachPrimaryMuscleAndACustomExerciseDoesNotCount()
    {
        IReadOnlyList<MuscleSetCount> counts = MuscleWeek.Count(
            [Sets("bench-press", 3), Sets("dip", 2), Sets("deadlift", 4), Sets(key: null, 9), Sets("not-in-the-catalog", 7)],
            s_monday,
            TimeZoneInfo.Utc);

        // Bench press and dip: chest and triceps. Deadlift: hamstrings, glutes and back.
        Assert.Equal(
            [("Chest", 5), ("Triceps", 5), ("Glutes", 4), ("Hamstrings", 4), ("Back", 4), ("Quadriceps", 0), ("Shoulders", 0), ("Calves", 0), ("Biceps", 0), ("Core", 0), ("Forearms", 0)],
            counts.Select(static count => (count.Muscle, count.Sets)));
    }

    [Fact]
    public void AWeekWithoutASetHasEachGroupWithZero()
    {
        IReadOnlyList<MuscleSetCount> counts = MuscleWeek.Count([Sets("bench-press", 3)], s_monday.AddDays(7), TimeZoneInfo.Utc);

        Assert.Equal(11, counts.Count);
        Assert.All(counts, static count => Assert.Equal(0, count.Sets));
    }

    [Theory]
    [InlineData("2026-12-06T22:30:00Z", 60, 0, "2026-11-30")]
    [InlineData("2026-12-06T23:10:00Z", 60, 0, "2026-12-07")]
    [InlineData("2026-12-07T00:30:00Z", -60, 60, "2026-11-30")]
    [InlineData("2026-12-06T23:10:00Z", null, 60, "2026-12-07")]
    [InlineData("2026-12-06T23:10:00Z", null, 0, "2026-11-30")]
    [InlineData("2027-01-01T12:00:00Z", 0, 0, "2026-12-28")]
    public void AWorkoutIsInTheWeekOfItsLocalStart(string startedAt, int? storedMinutes, int deviceMinutes, string monday)
    {
        TimeZoneInfo device = TimeZoneInfo.CreateCustomTimeZone("device", TimeSpan.FromMinutes(deviceMinutes), displayName: null, standardDisplayName: null);
        ActivitySetCount activity = new(
            DateTimeOffset.Parse(startedAt, System.Globalization.CultureInfo.InvariantCulture),
            storedMinutes is { } minutes ? TimeSpan.FromMinutes(minutes) : null,
            "bench-press",
            1);

        Assert.Equal(DateOnly.Parse(monday, System.Globalization.CultureInfo.InvariantCulture), MuscleWeek.MondayOf(activity, device));
    }

    private static ActivitySetCount Sets(string? key, int sets)
    {
        return new ActivitySetCount(s_wednesday, TimeSpan.Zero, key, sets);
    }
}

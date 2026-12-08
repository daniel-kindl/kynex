using System;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

/// <summary>
/// The History row of a finished workout (AC-024): its start, its end, its active time, its stored offset and its size,
/// the same values that the full workout gives.
/// </summary>
public sealed class WorkoutSummaryTests
{
    private static readonly DateTimeOffset s_start = new(2026, 12, 5, 18, 0, 0, TimeSpan.FromHours(1));

    [Fact]
    public void ASummaryHasTheTimesTheActiveTimeAndTheSizeOfTheWorkout()
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.Start(s_start));
        Guid squat = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddActivity(squat, Exercises.Custom("Squat", MeasurementForm.WeightAndReps)));
        Assert.Equal(SessionChange.Applied, session.RecordSet(squat, new WorkingSet(Guid.NewGuid(), Measurements.Lift(100m, 5), s_start.AddMinutes(5))));
        Assert.Equal(SessionChange.Applied, session.RecordSet(squat, new WorkingSet(Guid.NewGuid(), Measurements.Lift(100m, 5), s_start.AddMinutes(8))));
        Assert.Equal(SessionChange.Applied, session.AddCardioActivity(Guid.NewGuid(), CardioType.Running));
        Assert.Equal(SessionChange.Applied, session.Pause(s_start.AddMinutes(20)));
        Assert.Equal(SessionChange.Applied, session.Resume(s_start.AddMinutes(25)));
        Assert.Equal(SessionChange.Applied, session.Complete(s_start.AddMinutes(40)));

        WorkoutSummary summary = WorkoutSummary.Of(session);

        Assert.Equal(session.Id, summary.Id);
        Assert.Equal(s_start, summary.StartedAt);
        Assert.Equal(s_start.AddMinutes(40), summary.EndedAt);
        Assert.Equal(TimeSpan.FromMinutes(35), summary.ActiveDuration);
        Assert.Equal(session.UtcOffset, summary.UtcOffset);
        Assert.Equal(2, summary.ActivityCount);
        Assert.Equal(2, summary.SetCount);
    }

    [Fact]
    public void ASummaryKeepsTheStoredOffset()
    {
        DateTimeOffset start = new(2026, 12, 6, 0, 30, 0, TimeSpan.Zero);
        WorkoutSession stored = WorkoutSession.Restore(
            Guid.NewGuid(),
            WorkoutSessionState.Completed,
            [new ActivePeriod(start, start.AddMinutes(30))],
            [],
            rest: null,
            new SessionMetadata(1, Notes: null, TimeSpan.FromHours(-5)));

        Assert.Equal(TimeSpan.FromHours(-5), WorkoutSummary.Of(stored).UtcOffset);
    }

    [Fact]
    public void AWorkoutThatDidNotEndHasNoSummary()
    {
        WorkoutSession open = WorkoutSession.CreateDraft(Guid.NewGuid());
        _ = Assert.Throws<ArgumentException>(() => WorkoutSummary.Of(open));
        Assert.Equal(SessionChange.Applied, open.Start(s_start));
        _ = Assert.Throws<ArgumentException>(() => WorkoutSummary.Of(open));
    }
}

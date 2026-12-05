using System;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class MonotonicClockTests
{
    private static readonly DateTimeOffset T0 = new(2026, 12, 5, 18, 0, 0, TimeSpan.Zero);

    [Fact]
    public void TheClockStartsAtTheWallClockAndMovesWithTime()
    {
        ManualTimeProvider wall = new(T0);
        MonotonicClock clock = new(wall);

        wall.Advance(TimeSpan.FromSeconds(30));

        Assert.Equal(T0.AddSeconds(30), clock.GetUtcNow());
    }

    [Fact]
    public void AWallClockMovedBackDoesNotMoveTheClockBack()
    {
        ManualTimeProvider wall = new(T0);
        MonotonicClock clock = new(wall);
        wall.Advance(TimeSpan.FromSeconds(30));

        wall.MoveWallClock(TimeSpan.FromMinutes(-5));
        wall.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(T0.AddSeconds(40), clock.GetUtcNow());
    }

    [Fact]
    public void AWallClockMovedForwardDoesNotMoveTheClockForward()
    {
        ManualTimeProvider wall = new(T0);
        MonotonicClock clock = new(wall);

        wall.MoveWallClock(TimeSpan.FromHours(1));
        wall.Advance(TimeSpan.FromSeconds(10));

        Assert.Equal(T0.AddSeconds(10), clock.GetUtcNow());
    }

    [Fact]
    public void ANewClockReadsTheWallClockAgainAsANewProcessDoes()
    {
        ManualTimeProvider wall = new(T0);
        _ = new MonotonicClock(wall);
        wall.MoveWallClock(TimeSpan.FromMinutes(-5));

        Assert.Equal(T0.AddMinutes(-5), new MonotonicClock(wall).GetUtcNow());
    }

    [Fact]
    public void ARestKeepsCountingDownWhenTheWallClockChangesWhileTheProcessRuns()
    {
        ManualTimeProvider wall = new(T0);
        MonotonicClock clock = new(wall);
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Assert.Equal(SessionChange.Applied, session.Start(clock.GetUtcNow()));
        Guid squat = Guid.NewGuid();
        Assert.Equal(SessionChange.Applied, session.AddActivity(squat, Exercises.Custom("Squat", MeasurementForm.WeightAndReps)));
        Assert.Equal(SessionChange.Applied, session.StartRest(squat, clock.GetUtcNow(), TimeSpan.FromSeconds(90)));

        wall.MoveWallClock(TimeSpan.FromMinutes(-5));
        wall.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(TimeSpan.FromSeconds(60), session.GetRestRemaining(clock.GetUtcNow()));

        wall.MoveWallClock(TimeSpan.FromHours(1));
        wall.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(TimeSpan.FromSeconds(50), session.GetRestRemaining(clock.GetUtcNow()));
    }

    [Fact]
    public void TheClockNeedsAnInnerClock()
    {
        _ = Assert.Throws<ArgumentNullException>(() => new MonotonicClock(null!));
    }
}

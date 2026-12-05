using System;
using Kynex.Core.Training;
using Xunit;

namespace Kynex.Core.Tests.Training;

public sealed class RestDefaultTests
{
    [Theory]
    [InlineData(0)]
    [InlineData(45)]
    [InlineData(86_400)]
    public void ARestFromZeroSecondsToOneDayIsValid(int seconds)
    {
        Assert.True(RestTimer.IsValidDuration(TimeSpan.FromSeconds(seconds)));
    }

    [Fact]
    public void ARestThatIsNegativeLongerThanADayOrNotWholeSecondsIsInvalid()
    {
        Assert.False(RestTimer.IsValidDuration(TimeSpan.FromSeconds(-1)));
        Assert.False(RestTimer.IsValidDuration(TimeSpan.FromSeconds(86_401)));
        Assert.False(RestTimer.IsValidDuration(TimeSpan.FromMilliseconds(500)));
    }

    [Fact]
    public void ARoutineActivityHasNoRestOverrideUntilOneIsSet()
    {
        Routine routine = Routine.Create(Guid.NewGuid(), "Push");
        Guid bench = Guid.NewGuid();
        Assert.Equal(RoutineChange.Applied, routine.AddActivity(bench, Exercises.Custom("Bench", MeasurementForm.WeightAndReps)));

        Assert.Null(routine.Activities[0].Rest);
        Assert.Equal(RoutineChange.Applied, routine.SetActivityRest(bench, TimeSpan.FromSeconds(150)));
        Assert.Equal(TimeSpan.FromSeconds(150), routine.Activities[0].Rest);
        Assert.Equal(RoutineChange.Applied, routine.SetActivityRest(bench, rest: null));
        Assert.Null(routine.Activities[0].Rest);
    }

    [Fact]
    public void ARestOverrideForAnUnknownRoutineActivityIsRejected()
    {
        Routine routine = Routine.Create(Guid.NewGuid(), "Push");

        Assert.Equal(RoutineChange.UnknownActivity, routine.SetActivityRest(Guid.NewGuid(), TimeSpan.FromSeconds(60)));
    }

    [Fact]
    public void AnInvalidRoutineRestOverrideIsRefused()
    {
        Routine routine = Routine.Create(Guid.NewGuid(), "Push");
        Guid bench = Guid.NewGuid();
        Assert.Equal(RoutineChange.Applied, routine.AddActivity(bench, Exercises.Custom("Bench", MeasurementForm.WeightAndReps)));

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => routine.SetActivityRest(bench, TimeSpan.FromSeconds(-5)));
        Assert.Null(routine.Activities[0].Rest);
    }

    [Fact]
    public void ARestoredRoutineKeepsTheRestOverride()
    {
        RoutineActivity activity = new(Guid.NewGuid(), Exercises.Snapshot("Bench", MeasurementForm.WeightAndReps), [], TimeSpan.FromSeconds(120));

        Routine routine = Routine.Restore(Guid.NewGuid(), "Push", [activity]);

        Assert.Equal(TimeSpan.FromSeconds(120), routine.Activities[0].Rest);
    }

    [Fact]
    public void ASessionActivityKeepsTheRestOverrideOfItsRoutineActivity()
    {
        WorkoutSession session = WorkoutSession.CreateDraft(Guid.NewGuid());
        Guid bench = Guid.NewGuid();

        Assert.Equal(SessionChange.Applied, session.AddActivity(bench, Exercises.Snapshot("Bench", MeasurementForm.WeightAndReps), [], TimeSpan.FromSeconds(180)));

        Assert.Equal(TimeSpan.FromSeconds(180), session.Activities[0].RoutineRest);
        WorkoutSession restored = WorkoutSession.Restore(session.Id, session.State, session.ActivePeriods, session.Activities);
        Assert.Equal(TimeSpan.FromSeconds(180), restored.Activities[0].RoutineRest);
    }
}

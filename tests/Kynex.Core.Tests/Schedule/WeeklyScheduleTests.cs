using System;
using System.IO;
using System.Linq;
using Kynex.Core.Schedule;
using Xunit;

namespace Kynex.Core.Tests.Schedule;

/// <summary>AC-022 and AC-023: the weekly schedule keeps assignments on weekdays, and the reminders start off.</summary>
public sealed class WeeklyScheduleTests
{
    private static readonly DateOnly s_monday = new(2026, 12, 7);

    [Fact]
    public void ANewScheduleHasNoAssignmentAndRemindersAreOff()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();

        Assert.Empty(schedule.Assignments);
        Assert.Empty(schedule.Skips);
        Assert.False(schedule.RemindersEnabled);
    }

    [Fact]
    public void AssignPlansARoutineOnAWeekdayWithNoReminderTime()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid id = Guid.NewGuid();
        Guid routineId = Guid.NewGuid();

        ScheduleChange change = schedule.Assign(id, routineId, DayOfWeek.Wednesday);

        Assert.Equal(ScheduleChange.Applied, change);
        ScheduleAssignment assignment = Assert.Single(schedule.Assignments);
        Assert.Equal(new ScheduleAssignment(id, routineId, DayOfWeek.Wednesday, ReminderTime: null), assignment);
    }

    [Fact]
    public void ASecondRoutineOnTheSameWeekdayIsAllowed()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();

        Assert.Equal(ScheduleChange.Applied, schedule.Assign(Guid.NewGuid(), Guid.NewGuid(), DayOfWeek.Monday));
        Assert.Equal(ScheduleChange.Applied, schedule.Assign(Guid.NewGuid(), Guid.NewGuid(), DayOfWeek.Monday));

        Assert.Equal(2, schedule.Assignments.Count);
    }

    [Fact]
    public void TheSameRoutineTwiceOnOneWeekdayIsRefusedAndKeepsTheSchedule()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid routineId = Guid.NewGuid();
        _ = schedule.Assign(Guid.NewGuid(), routineId, DayOfWeek.Monday);

        ScheduleChange change = schedule.Assign(Guid.NewGuid(), routineId, DayOfWeek.Monday);

        Assert.Equal(ScheduleChange.DuplicateAssignment, change);
        _ = Assert.Single(schedule.Assignments);
    }

    [Fact]
    public void TheSameRoutineOnTwoWeekdaysIsAllowed()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid routineId = Guid.NewGuid();

        Assert.Equal(ScheduleChange.Applied, schedule.Assign(Guid.NewGuid(), routineId, DayOfWeek.Monday));
        Assert.Equal(ScheduleChange.Applied, schedule.Assign(Guid.NewGuid(), routineId, DayOfWeek.Thursday));
    }

    [Fact]
    public void ARepeatedAssignmentIdentifierIsRefused()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid id = Guid.NewGuid();
        _ = schedule.Assign(id, Guid.NewGuid(), DayOfWeek.Monday);

        ScheduleChange change = schedule.Assign(id, Guid.NewGuid(), DayOfWeek.Friday);

        Assert.Equal(ScheduleChange.DuplicateIdentifier, change);
        _ = Assert.Single(schedule.Assignments);
    }

    [Fact]
    public void AnUndefinedWeekdayIsRefused()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();

        _ = Assert.Throws<ArgumentOutOfRangeException>(() => schedule.Assign(Guid.NewGuid(), Guid.NewGuid(), (DayOfWeek)7));
    }

    [Fact]
    public void MoveChangesTheWeekdayAndKeepsTheRoutineAndTheTime()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid id = Guid.NewGuid();
        Guid routineId = Guid.NewGuid();
        _ = schedule.Assign(id, routineId, DayOfWeek.Monday);
        _ = schedule.SetReminderTime(id, new TimeOnly(18, 30));

        ScheduleChange change = schedule.Move(id, DayOfWeek.Saturday);

        Assert.Equal(ScheduleChange.Applied, change);
        Assert.Equal(new ScheduleAssignment(id, routineId, DayOfWeek.Saturday, new TimeOnly(18, 30)), Assert.Single(schedule.Assignments));
    }

    [Fact]
    public void MoveToAWeekdayThatHasTheRoutineIsRefused()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid routineId = Guid.NewGuid();
        Guid first = Guid.NewGuid();
        _ = schedule.Assign(first, routineId, DayOfWeek.Monday);
        _ = schedule.Assign(Guid.NewGuid(), routineId, DayOfWeek.Friday);

        ScheduleChange change = schedule.Move(first, DayOfWeek.Friday);

        Assert.Equal(ScheduleChange.DuplicateAssignment, change);
        Assert.Equal(DayOfWeek.Monday, schedule.Assignments.Single(assignment => assignment.Id == first).Day);
    }

    [Fact]
    public void MoveOfAnUnknownAssignmentIsRefused()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();

        Assert.Equal(ScheduleChange.UnknownAssignment, schedule.Move(Guid.NewGuid(), DayOfWeek.Friday));
    }

    [Fact]
    public void MoveClearsTheSkipsOfTheAssignmentBecauseTheirDatesNoLongerMatch()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid id = Guid.NewGuid();
        Guid other = Guid.NewGuid();
        _ = schedule.Assign(id, Guid.NewGuid(), DayOfWeek.Monday);
        _ = schedule.Assign(other, Guid.NewGuid(), DayOfWeek.Monday);
        _ = schedule.Skip(id, s_monday);
        _ = schedule.Skip(other, s_monday);

        _ = schedule.Move(id, DayOfWeek.Tuesday);

        Assert.False(schedule.IsSkipped(id, s_monday));
        Assert.True(schedule.IsSkipped(other, s_monday));
    }

    [Fact]
    public void MoveToTheSameWeekdayChangesNothing()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid id = Guid.NewGuid();
        _ = schedule.Assign(id, Guid.NewGuid(), DayOfWeek.Monday);
        _ = schedule.Skip(id, s_monday);

        ScheduleChange change = schedule.Move(id, DayOfWeek.Monday);

        Assert.Equal(ScheduleChange.Applied, change);
        Assert.True(schedule.IsSkipped(id, s_monday));
    }

    [Fact]
    public void SkipMarksADateOfTheAssignmentAndKeepsTheAssignment()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid id = Guid.NewGuid();
        _ = schedule.Assign(id, Guid.NewGuid(), DayOfWeek.Monday);
        ScheduleAssignment before = Assert.Single(schedule.Assignments);

        ScheduleChange change = schedule.Skip(id, s_monday);

        Assert.Equal(ScheduleChange.Applied, change);
        Assert.True(schedule.IsSkipped(id, s_monday));
        Assert.False(schedule.IsSkipped(id, s_monday.AddDays(7)));
        Assert.Equal(before, Assert.Single(schedule.Assignments));
        Assert.Equal(new SkippedOccurrence(id, s_monday), Assert.Single(schedule.Skips));
    }

    [Fact]
    public void SkipOfADateWithAnotherWeekdayIsRefused()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid id = Guid.NewGuid();
        _ = schedule.Assign(id, Guid.NewGuid(), DayOfWeek.Monday);

        ScheduleChange change = schedule.Skip(id, s_monday.AddDays(1));

        Assert.Equal(ScheduleChange.WrongWeekday, change);
        Assert.Empty(schedule.Skips);
    }

    [Fact]
    public void SkipOfAnUnknownAssignmentIsRefused()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();

        Assert.Equal(ScheduleChange.UnknownAssignment, schedule.Skip(Guid.NewGuid(), s_monday));
    }

    [Fact]
    public void ASecondSkipOfTheSameDateChangesNothing()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid id = Guid.NewGuid();
        _ = schedule.Assign(id, Guid.NewGuid(), DayOfWeek.Monday);
        _ = schedule.Skip(id, s_monday);

        Assert.Equal(ScheduleChange.Applied, schedule.Skip(id, s_monday));

        _ = Assert.Single(schedule.Skips);
    }

    [Fact]
    public void UnskipRemovesTheMark()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid id = Guid.NewGuid();
        _ = schedule.Assign(id, Guid.NewGuid(), DayOfWeek.Monday);
        _ = schedule.Skip(id, s_monday);

        ScheduleChange change = schedule.Unskip(id, s_monday);

        Assert.Equal(ScheduleChange.Applied, change);
        Assert.False(schedule.IsSkipped(id, s_monday));
    }

    [Fact]
    public void UnskipOfADateThatIsNotSkippedChangesNothing()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid id = Guid.NewGuid();
        _ = schedule.Assign(id, Guid.NewGuid(), DayOfWeek.Monday);

        Assert.Equal(ScheduleChange.Applied, schedule.Unskip(id, s_monday));
        Assert.Equal(ScheduleChange.UnknownAssignment, schedule.Unskip(Guid.NewGuid(), s_monday));
    }

    [Fact]
    public void RemoveDeletesTheAssignmentAndItsSkips()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid id = Guid.NewGuid();
        Guid kept = Guid.NewGuid();
        _ = schedule.Assign(id, Guid.NewGuid(), DayOfWeek.Monday);
        _ = schedule.Assign(kept, Guid.NewGuid(), DayOfWeek.Monday);
        _ = schedule.Skip(id, s_monday);
        _ = schedule.Skip(kept, s_monday);

        ScheduleChange change = schedule.Remove(id);

        Assert.Equal(ScheduleChange.Applied, change);
        Assert.Equal(kept, Assert.Single(schedule.Assignments).Id);
        Assert.Equal(new SkippedOccurrence(kept, s_monday), Assert.Single(schedule.Skips));
        Assert.Equal(ScheduleChange.UnknownAssignment, schedule.Remove(id));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(6, 5)]
    [InlineData(23, 59)]
    public void AReminderTimeInWholeMinutesIsAccepted(int hour, int minute)
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid id = Guid.NewGuid();
        _ = schedule.Assign(id, Guid.NewGuid(), DayOfWeek.Monday);

        ScheduleChange change = schedule.SetReminderTime(id, new TimeOnly(hour, minute));

        Assert.Equal(ScheduleChange.Applied, change);
        Assert.Equal(new TimeOnly(hour, minute), Assert.Single(schedule.Assignments).ReminderTime);
    }

    [Fact]
    public void AReminderTimeWithSecondsIsRefused()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid id = Guid.NewGuid();
        _ = schedule.Assign(id, Guid.NewGuid(), DayOfWeek.Monday);

        ScheduleChange change = schedule.SetReminderTime(id, new TimeOnly(18, 30, 15));

        Assert.Equal(ScheduleChange.InvalidTime, change);
        Assert.Null(Assert.Single(schedule.Assignments).ReminderTime);
    }

    [Fact]
    public void NoTimeClearsTheReminderTime()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        Guid id = Guid.NewGuid();
        _ = schedule.Assign(id, Guid.NewGuid(), DayOfWeek.Monday);
        _ = schedule.SetReminderTime(id, new TimeOnly(7, 0));

        ScheduleChange change = schedule.SetReminderTime(id, time: null);

        Assert.Equal(ScheduleChange.Applied, change);
        Assert.Null(Assert.Single(schedule.Assignments).ReminderTime);
    }

    [Fact]
    public void AReminderTimeForAnUnknownAssignmentIsRefused()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();

        Assert.Equal(ScheduleChange.UnknownAssignment, schedule.SetReminderTime(Guid.NewGuid(), new TimeOnly(7, 0)));
    }

    [Fact]
    public void TheReminderSwitchChangesAndKeepsTheAssignments()
    {
        WeeklySchedule schedule = WeeklySchedule.Create();
        _ = schedule.Assign(Guid.NewGuid(), Guid.NewGuid(), DayOfWeek.Monday);

        schedule.SetRemindersEnabled(enabled: true);

        Assert.True(schedule.RemindersEnabled);
        _ = Assert.Single(schedule.Assignments);

        schedule.SetRemindersEnabled(enabled: false);

        Assert.False(schedule.RemindersEnabled);
    }

    [Fact]
    public void RestoreGivesTheStoredScheduleAndRefusesAnInconsistentOne()
    {
        Guid id = Guid.NewGuid();
        ScheduleAssignment assignment = new(id, Guid.NewGuid(), DayOfWeek.Monday, new TimeOnly(18, 0));

        WeeklySchedule restored = WeeklySchedule.Restore(remindersEnabled: true, [assignment], [new SkippedOccurrence(id, s_monday)]);

        Assert.True(restored.RemindersEnabled);
        Assert.Equal(assignment, Assert.Single(restored.Assignments));
        Assert.True(restored.IsSkipped(id, s_monday));
        _ = Assert.Throws<InvalidDataException>(() => WeeklySchedule.Restore(remindersEnabled: false, [assignment, assignment], []));
        _ = Assert.Throws<InvalidDataException>(() => WeeklySchedule.Restore(remindersEnabled: false, [assignment], [new SkippedOccurrence(Guid.NewGuid(), s_monday)]));
        _ = Assert.Throws<InvalidDataException>(() => WeeklySchedule.Restore(remindersEnabled: false, [assignment], [new SkippedOccurrence(id, s_monday.AddDays(1))]));
    }
}
